using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>How much a problem matters: an error stops the game from using the character as meant, a warning is likely a mistake, a note is something to know.</summary>
	public enum ProblemSeverity
	{
		Error,
		Warning,
		Note
	}

	/// <summary>The part of a character a problem is about, so the workbench shows it beside that part.</summary>
	public enum ProblemPlace
	{
		Name,
		Body,
		Stats,
		Abilities,
		Roster,
		Portraits,
		Lore
	}

	/// <summary>A problem a character has, as a code with its values (never words: CharacterWords words it), how much it matters, where it shows, and the fix it suggests as a code with values too.</summary>
	public sealed class CharacterProblem
	{
		/// <summary>What the problem is (CharacterProblems' codes).</summary>
		public string Code;

		/// <summary>How much it matters.</summary>
		public ProblemSeverity Severity;

		/// <summary>The part it is about.</summary>
		public ProblemPlace Place;

		/// <summary>Its values by name (a level, a stat, an ability id, ...), each as text.</summary>
		public Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The fix it suggests (CharacterProblems' fix codes).</summary>
		public string Fix;

		/// <summary>The fix's values by name.</summary>
		public Dictionary<string, string> FixValues = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>Other fixes it suggests beside Fix (fix codes, with the same values), in the order offered.</summary>
		public List<string> MoreFixes = new List<string>();

		/// <summary>A value by name, or null.</summary>
		public string this[string name] => Values.TryGetValue(name, out string value) ? value : null;

		/// <summary>The problem in the log's words (code and values), for developers.</summary>
		public override string ToString()
		{
			return Severity.ToString().ToLowerInvariant() + " " + Code + (Values.Count == 0 ? "" : " {" + string.Join(", ", Values.Select(v => v.Key + "=" + v.Value)) + "}") + " -> " + Fix + (FixValues.Count == 0 ? "" : " {" + string.Join(", ", FixValues.Select(v => v.Key + "=" + v.Value)) + "}");
		}
	}

	/// <summary>The problem and fix codes the checks give.</summary>
	public static class CharacterProblems
	{
		public const string NoName = "no_name";
		public const string NoBody = "no_body";
		public const string NoStand = "no_stand";
		public const string ArtNotMade = "art_not_made";
		public const string ArtUnusable = "art_unusable";
		public const string BodyNotLoaded = "body_not_loaded";
		public const string NoHealth = "no_health";
		public const string HeroLevels = "hero_levels";
		public const string NoBasicAttack = "no_basic_attack";
		public const string UnknownBasicAttack = "unknown_basic_attack";
		public const string UnknownTrait = "unknown_trait";
		public const string UnknownPick = "unknown_pick";
		public const string NoPicks = "no_picks";
		public const string FreePickSlots = "free_pick_slots";
		public const string AlwaysOnBasic = "always_on_basic";
		public const string AlwaysOnPick = "always_on_pick";
		public const string TooManyPicks = "too_many_picks";
		public const string StatUnusual = "stat_unusual";
		public const string IdTakenByGame = "id_taken_by_game";
		public const string IdTakenInMod = "id_taken_in_mod";
		public const string NoPortrait = "no_portrait";
		public const string LockedForever = "locked_forever";
		public const string NoLore = "no_lore";
		public const string NotOnRoster = "not_on_roster";
		public const string NeverUsedByEnemies = "never_used_by_enemies";
		public const string AbilityAnimationMissing = "ability_animation_missing";
		public const string AbilityAnimationsGrouped = "ability_animations_grouped";
		public const string UntargetableForGood = "untargetable_for_good";
		public const string SkillsPastKeys = "skills_past_keys";
		public const string FeetOff = "feet_off";
		public const string AbilityModMissing = "ability_mod_missing";
		public const string NeedUpdated = "need_updated";

		public const string FixName = "type_name";
		public const string FixBody = "pick_body";
		public const string FixStand = "draw_stand";
		public const string FixArt = "save_art";
		public const string FixArtFile = "fix_art";
		public const string FixHealth = "set_health";
		public const string FixLevels = "add_levels";
		public const string FixBasicAttack = "pick_basic_attack";
		public const string FixAbility = "pick_ability";
		public const string FixPick = "add_pick";
		public const string FixMakeAlwaysOn = "make_always_on";
		public const string FixTakeOutExtra = "take_out_extra";
		public const string FixStat = "set_stat";
		public const string FixRename = "rename";
		public const string FixPortrait = "add_portrait";
		public const string FixUnlock = "name_unlock";
		public const string FixLore = "write_lore";
		public const string FixRoster = "put_on_roster";
		public const string FixAi = "set_ai";
		public const string FixAnimation = "add_animation";
		public const string FixFeet = "line_up_feet";
		public const string FixTiming = "open_timing";
		public const string FixDrawPoses = "draw_poses";
		public const string FixMarkChecked = "mark_checked";
	}

	/// <summary>What the checks need besides the draft: the game (its units, unique ids, abilities, heroes' and enemies' stats, its bodies' animations), the mod's abilities and its other units, the other mods' abilities with whether each loads and the updates of the mods it needs (ModNeeds), and the animations the character's body has when known otherwise (the Art module's output for Krita and Aseprite files).</summary>
	public sealed class CharacterCheckContext
	{
		/// <summary>The game's content, or null when not known (its checks are then left out).</summary>
		public ICharacterSource Game;

		/// <summary>The mod's abilities by id (their behaviour flags).</summary>
		public IReadOnlyDictionary<string, string> ModAbilities = new Dictionary<string, string>();

		/// <summary>The abilities of the other mods of the mod's folder (and those its needs remember from a mod no longer there), by id, each with the mod it comes from and whether that loads (ModNeeds.OtherAbilities).</summary>
		public IReadOnlyDictionary<string, ThingSource> OtherAbilities = new Dictionary<string, ThingSource>();

		/// <summary>The other mods' abilities' behaviour flags, by id.</summary>
		public IReadOnlyDictionary<string, string> OtherBehaviors = new Dictionary<string, string>();

		/// <summary>The mods the mod needs that are newer in the folder than the version each was last checked with (ModNeeds.Updates).</summary>
		public IReadOnlyList<NeedUpdate> NeedUpdates = new List<NeedUpdate>();

		/// <summary>The mod's other units (not the character's own levels), by id, with the file each is in (relative to the mod).</summary>
		public IReadOnlyDictionary<string, string> ModUnits = new Dictionary<string, string>();

		/// <summary>The body's animations, when the caller knows them (null: read from its flipbook folder, or asked of the game).</summary>
		public IReadOnlyCollection<string> BodyAnimations;

		/// <summary>The usual stat ranges of the game's heroes (null: made from Game when needed).</summary>
		public CharacterStatRanges HeroRanges;

		/// <summary>The usual stat ranges of the game's enemies (null: made from Game when needed).</summary>
		public CharacterStatRanges EnemyRanges;

		/// <summary>An enemy's abilities the game's AI would never use (usable, without an AI it reads: AiLookup.NeverUsed), when the caller knows them (null: not checked).</summary>
		public IReadOnlyCollection<string> NeverUsedByEnemies;

		/// <summary>The animations the character's body can play in a fight (its unit view's, with the stand-ins the game makes for a flipbook), as the stage found them; null when not known (its abilities' animations are then not checked).</summary>
		public IReadOnlyCollection<string> BodyPlays;

		/// <summary>Every animation the character's unit view knows by name (played or not: one its body's art lacks is drawable with its own art), as the stage found them; null when not known.</summary>
		public IReadOnlyCollection<string> BodyNames;

		/// <summary>An ability's JSON by id as the game reads it (the mod's, else the game's), or null; null when not known.</summary>
		public Func<string, Ironhide.IronJSON.JSONNode> AbilityJson;

		/// <summary>A modifier's JSON by name (the mod's abilities', else the game's), or null.</summary>
		public Func<string, Ironhide.IronJSON.JSONNode> ModifierJson;

		/// <summary>What the character's body has (its animations, the moments each fires, its attach points), as the stage drew it; null when not known (what its abilities need of it is then not checked: BodyNeedChecks).</summary>
		public BodyFacts Body;

		/// <summary>An effect's parts by name (the moments they start and stop on, the points they show at), the mod's or the game's; null when not known.</summary>
		public Func<string, IReadOnlyList<EffectPart>> EffectParts;

		/// <summary>The names the character's unit fields are checked against (null: the game's units' and the mod's, CharacterFieldChecks.NamesFor).</summary>
		public CharacterFieldNames FieldNames;

		/// <summary>The context for a draft in its mod: the game, the mod's abilities and its units other than the draft's levels.</summary>
		public static CharacterCheckContext For(CharacterDraft draft, ICharacterSource game)
		{
			HashSet<(string, string)> own = new HashSet<(string, string)>((draft.files?.levelUnits ?? new List<CharacterUnit>()).Where(u => u.File?.Path != null).Select(u => (System.IO.Path.GetFullPath(u.File.Path), u.Id)));
			Dictionary<string, string> units = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (CharacterUnitFile file in CharacterUnits.InMod(draft.ModRoot))
			{
				foreach (CharacterUnit unit in file.Units.Where(u => !own.Contains((System.IO.Path.GetFullPath(file.Path), u.Id))))
				{
					if (!units.ContainsKey(unit.Id))
					{
						units[unit.Id] = CharacterFiles.Relative(draft.ModRoot, file.Path);
					}
				}
			}
			Dictionary<string, Ironhide.IronJSON.JSONNode> modJson = CharacterFiles.ModAbilityFiles(draft.ModRoot);
			Dictionary<string, Ironhide.IronJSON.JSONNode> modModifiers = CharacterAnimations.Modifiers(modJson.Values);
			Dictionary<string, ThingSource> others = ModNeeds.OtherAbilities(draft.ModRoot, out Dictionary<string, Ironhide.IronJSON.JSONNode> otherJson);
			Dictionary<string, Ironhide.IronJSON.JSONNode> otherModifiers = CharacterAnimations.Modifiers(otherJson.Values);
			return new CharacterCheckContext
			{
				Game = game,
				ModAbilities = CharacterFiles.Behaviors(modJson),
				ModUnits = units,
				OtherAbilities = others,
				OtherBehaviors = CharacterFiles.Behaviors(otherJson),
				NeedUpdates = ModNeeds.Updates(draft.ModRoot),
				AbilityJson = id => id != null && modJson.TryGetValue(id, out Ironhide.IronJSON.JSONNode own) ? own : id != null && otherJson.TryGetValue(id, out Ironhide.IronJSON.JSONNode other) ? other : game?.AbilityJson(id),
				ModifierJson = name => name != null && modModifiers.TryGetValue(name, out Ironhide.IronJSON.JSONNode own) ? own : name != null && otherModifiers.TryGetValue(name, out Ironhide.IronJSON.JSONNode other) ? other : game?.ModifierJson(name)
			};
		}
	}

	/// <summary>A character's problems, as codes with values (CharacterProblem), each with the fix it suggests: no name, no body or one without Stand, art files (Krita, Aseprite) not made into frames yet, no health, a hero without three levels, no or unknown abilities (another mod's counted while that mod loads, else which mod is off or missing said), an ability of a needed mod that is newer than it was last checked with, an enemy's abilities its AI would never use, empty level picks, stats outside the game's usual range, its id or unique id taken by the game or another unit of the mod, a hero without portraits, locked for good, without lore or off the roster, a hero with more skills to use at once than the skill bar's five keys reach, a fight portrait pose showing no head (CharacterPortraitChecks), its sounds' and words' problems (CharacterPanelChecks: a moment with no sound where the game's units of its kind have one among them) and its unit fields' problems as the game's parser reads them (CharacterFieldChecks). The checks that take longer (the game's own, the feet of its frames) run in the background on the workbench (WorkbenchSession.Checks).</summary>
	public static class CharacterChecks
	{
		/// <summary>The draft's problems, errors first.</summary>
		public static List<CharacterProblem> Of(CharacterDraft draft, CharacterCheckContext context)
		{
			context = context ?? new CharacterCheckContext();
			List<CharacterProblem> problems = new List<CharacterProblem>();
			bool hero = draft.Kind == CharacterKind.Hero;
			if (string.IsNullOrWhiteSpace(draft.Name.InEnglish) && (draft.NameKey == null || context.Game?.Text(CharacterIds.NameText(draft.NameKey), CharacterText.English) == null))
			{
				problems.Add(Problem(CharacterProblems.NoName, ProblemSeverity.Error, ProblemPlace.Name, CharacterProblems.FixName));
			}
			Body(draft, context, problems);
			Stats(draft, context, problems, hero);
			Abilities(draft, context, problems, hero);
			AbilityAnimations(draft, context, problems);
			BodyNeedChecks.Add(draft, context, problems);
			FightStates(draft, context, problems);
			Ids(draft, context, problems);
			if (hero)
			{
				Hero(draft, problems);
				CharacterHeroChecks.Add(draft, context.Game, problems);
			}
			problems.AddRange(CharacterPortraitChecks.Of(draft, context.Game));
			problems.AddRange(CharacterPanelChecks.Of(draft, context.Game));
			problems.AddRange(CharacterFieldChecks.Of(draft, context.FieldNames ?? CharacterFieldChecks.NamesFor(draft, context.Game), context.Game));
			return problems.OrderBy(p => p.Severity).ToList();
		}

		private static void Body(CharacterDraft draft, CharacterCheckContext context, List<CharacterProblem> problems)
		{
			CharacterBody body = draft.Body;
			if (body.Kind == BodyKind.None || string.IsNullOrEmpty(body.Model))
			{
				problems.Add(Problem(CharacterProblems.NoBody, ProblemSeverity.Error, ProblemPlace.Body, CharacterProblems.FixBody));
				return;
			}
			IReadOnlyCollection<string> animations = context.BodyAnimations ?? (IReadOnlyCollection<string>)body.Animations ?? (body.Kind == BodyKind.Game || body.Kind == BodyKind.Repaint ? context.Game?.Animations(body.Model, body.MetaExo) : null);
			if (body.Kind == BodyKind.Krita && animations == null)
			{
				problems.Add(Problem(CharacterProblems.ArtNotMade, ProblemSeverity.Warning, ProblemPlace.Body, CharacterProblems.FixArt, new[] { ("files", body.Sources.Count.ToString(CultureInfo.InvariantCulture)) }));
				return;
			}
			if (animations != null && !animations.Contains("Stand"))
			{
				problems.Add(Problem(CharacterProblems.NoStand, ProblemSeverity.Error, ProblemPlace.Body, CharacterProblems.FixStand));
			}
		}

		private static void Stats(CharacterDraft draft, CharacterCheckContext context, List<CharacterProblem> problems, bool hero)
		{
			if (hero && draft.Levels.Count < CharacterIds.MaxLevels)
			{
				problems.Add(Problem(CharacterProblems.HeroLevels, ProblemSeverity.Error, ProblemPlace.Stats, CharacterProblems.FixLevels, new[] { ("count", Text(draft.Levels.Count)) }));
			}
			CharacterStatRanges ranges = hero ? context.HeroRanges ?? (context.HeroRanges = Ranges(context.Game, true)) : context.EnemyRanges ?? (context.EnemyRanges = Ranges(context.Game, false));
			for (int i = 0; i < draft.Levels.Count; i++)
			{
				CharacterLevel level = draft.Levels[i];
				string place = Text(i + 1);
				if ((level.Get(CharacterStats.Health) ?? 0) <= 0)
				{
					problems.Add(Problem(CharacterProblems.NoHealth, ProblemSeverity.Error, ProblemPlace.Stats, CharacterProblems.FixHealth, new[] { ("level", place) }, new[] { ("level", place) }));
				}
				foreach (string stat in CharacterStats.Main)
				{
					double? value = level.Get(stat);
					(double min, double max)? usual = ranges?.Of(stat, i + 1) ?? ranges?.Of(stat, 1);
					if (value == null || usual == null || (value >= usual.Value.min && value <= usual.Value.max))
					{
						continue;
					}
					double nearest = value < usual.Value.min ? usual.Value.min : usual.Value.max;
					problems.Add(Problem(CharacterProblems.StatUnusual, ProblemSeverity.Warning, ProblemPlace.Stats, CharacterProblems.FixStat, new[] { ("stat", stat), ("level", place), ("value", Text(value.Value)), ("min", Text(usual.Value.min)), ("max", Text(usual.Value.max)) }, new[] { ("stat", stat), ("level", place), ("value", Text(nearest)) }));
				}
			}
		}

		private static void Abilities(CharacterDraft draft, CharacterCheckContext context, List<CharacterProblem> problems, bool hero)
		{
			Func<string, bool> known = id => Known(context, id);
			if (string.IsNullOrEmpty(draft.BasicAttack))
			{
				problems.Add(Problem(CharacterProblems.NoBasicAttack, ProblemSeverity.Error, ProblemPlace.Abilities, CharacterProblems.FixBasicAttack));
			}
			else if (FromModNotLoading(context, draft.BasicAttack) is ThingSource basicFrom)
			{
				problems.Add(ModMissing(draft.BasicAttack, basicFrom, "basic", null, CharacterProblems.FixBasicAttack));
			}
			else if (!known(draft.BasicAttack))
			{
				problems.Add(Problem(CharacterProblems.UnknownBasicAttack, ProblemSeverity.Error, ProblemPlace.Abilities, CharacterProblems.FixBasicAttack, new[] { ("ability", draft.BasicAttack) }));
			}
			else if (AlwaysOn(context, draft.BasicAttack))
			{
				problems.Add(Problem(CharacterProblems.AlwaysOnBasic, ProblemSeverity.Error, ProblemPlace.Abilities, CharacterProblems.FixBasicAttack, new[] { ("ability", draft.BasicAttack), ("name", Name(context, draft.BasicAttack)) }));
			}
			foreach (string trait in draft.Traits.Where(t => !string.IsNullOrEmpty(t) && !known(t)))
			{
				problems.Add(FromModNotLoading(context, trait) is ThingSource traitFrom ? ModMissing(trait, traitFrom, "trait", null, CharacterProblems.FixAbility) : Problem(CharacterProblems.UnknownTrait, ProblemSeverity.Error, ProblemPlace.Abilities, CharacterProblems.FixAbility, new[] { ("ability", trait) }, new[] { ("ability", trait) }));
			}
			NeedUpdates(draft, context, problems);
			if (!hero)
			{
				foreach (string never in context.NeverUsedByEnemies ?? new string[0])
				{
					problems.Add(Problem(CharacterProblems.NeverUsedByEnemies, ProblemSeverity.Warning, ProblemPlace.Abilities, CharacterProblems.FixAi, new[] { ("ability", never) }, new[] { ("ability", never) }));
				}
				return;
			}
			for (int i = 0; i < draft.Picks.Count; i++)
			{
				string place = Text(i + 1);
				List<string> picks = draft.Picks[i].Where(p => !string.IsNullOrEmpty(p)).ToList();
				foreach (string pick in picks.Where(p => !known(p)))
				{
					problems.Add(FromModNotLoading(context, pick) is ThingSource pickFrom ? ModMissing(pick, pickFrom, "pick", place, CharacterProblems.FixAbility) : Problem(CharacterProblems.UnknownPick, ProblemSeverity.Error, ProblemPlace.Abilities, CharacterProblems.FixAbility, new[] { ("ability", pick), ("level", place) }, new[] { ("ability", pick) }));
				}
				foreach (string pick in picks.Where(p => known(p) && AlwaysOn(context, p)))
				{
					problems.Add(Problem(CharacterProblems.AlwaysOnPick, ProblemSeverity.Error, ProblemPlace.Abilities, CharacterProblems.FixMakeAlwaysOn, new[] { ("ability", pick), ("name", Name(context, pick)), ("level", place) }, new[] { ("ability", pick), ("name", Name(context, pick)), ("level", place) }));
				}
				int most = CharacterDraft.MostPicksAt(i);
				if (picks.Count > most)
				{
					problems.Add(Problem(CharacterProblems.TooManyPicks, ProblemSeverity.Error, ProblemPlace.Abilities, CharacterProblems.FixTakeOutExtra, new[] { ("level", place), ("count", Text(picks.Count)), ("most", Text(most)) }, new[] { ("level", place), ("count", Text(picks.Count - most)) }));
				}
				int slots = Math.Min(Math.Max(draft.PickSlots[i], picks.Count), most);
				if (picks.Count == 0)
				{
					problems.Add(Problem(CharacterProblems.NoPicks, ProblemSeverity.Error, ProblemPlace.Abilities, CharacterProblems.FixPick, new[] { ("level", place) }, new[] { ("level", place) }));
				}
				else if (picks.Count < slots)
				{
					problems.Add(Problem(CharacterProblems.FreePickSlots, ProblemSeverity.Note, ProblemPlace.Abilities, CharacterProblems.FixPick, new[] { ("level", place), ("free", Text(slots - picks.Count)), ("slots", Text(slots)) }, new[] { ("level", place) }));
				}
			}
			int count = SkillsToUse(draft, context, known);
			if (count > SkillKeys)
			{
				problems.Add(Problem(CharacterProblems.SkillsPastKeys, ProblemSeverity.Note, ProblemPlace.Abilities, null, new[] { ("count", Text(count)), ("keys", Text(SkillKeys)) }));
			}
		}

		/// <summary>Whether an ability is one the character can use: the mod's, the game's, or another mod's of its folder that loads (all, when the game isn't known).</summary>
		public static bool Known(CharacterCheckContext context, string id)
		{
			return context.ModAbilities.ContainsKey(id) || context.Game == null || context.Game.AbilityBehavior(id) != null || (context.OtherAbilities.TryGetValue(id, out ThingSource from) && from.State == NeedState.On);
		}

		/// <summary>The other mod an ability neither the mod nor the game has comes from, when that mod doesn't load (switched off, skipped by the game, or no longer in the folder), else null.</summary>
		private static ThingSource FromModNotLoading(CharacterCheckContext context, string id)
		{
			if (string.IsNullOrEmpty(id) || context.ModAbilities.ContainsKey(id) || context.Game?.AbilityBehavior(id) != null)
			{
				return null;
			}
			return context.OtherAbilities.TryGetValue(id, out ThingSource from) && from.State != NeedState.On ? from : null;
		}

		/// <summary>An ability from another mod that doesn't load, as a problem: the ability (and its name in that mod's text, when the mod is there), the mod, why it doesn't load (off, won't load with the game's reason, missing) and where the character has it (its basic attack, always has, a level's pick).</summary>
		private static CharacterProblem ModMissing(string ability, ThingSource from, string slot, string level, string fix)
		{
			string state = from.State == NeedState.Off ? "off" : from.State == NeedState.WontLoad ? "wont_load" : "missing";
			string name = from.ModRoot != null ? AbilityFiles.NameOf(from.ModRoot, ability, CharacterText.English) : ability;
			List<(string, string)> values = new List<(string, string)> { ("ability", ability), ("name", name), ("mod", from.ModName ?? from.ModId), ("state", state), ("why", from.Problem ?? ""), ("slot", slot) };
			if (level != null)
			{
				values.Add(("level", level));
			}
			return Problem(CharacterProblems.AbilityModMissing, ProblemSeverity.Error, ProblemPlace.Abilities, fix, values.ToArray(), new[] { ("ability", ability) });
		}

		/// <summary>For each mod the mod needs that is newer than the version it was last checked with and whose abilities the character has, a note to try it and mark it checked (ModNeeds.Checked), said plainly when the new version is outside the versions the mod says work (the game then skips the mod).</summary>
		private static void NeedUpdates(CharacterDraft draft, CharacterCheckContext context, List<CharacterProblem> problems)
		{
			HashSet<string> has = new HashSet<string>(new[] { draft.BasicAttack }.Concat(draft.Traits).Concat(draft.Picks.SelectMany(p => p)).Where(id => !string.IsNullOrEmpty(id)).Select(id => ModUseKinds.Ability + ":" + id), StringComparer.Ordinal);
			foreach (NeedUpdate update in context.NeedUpdates.Where(u => u.Uses.Any(has.Contains)))
			{
				problems.Add(Problem(CharacterProblems.NeedUpdated, update.Outside ? ProblemSeverity.Error : ProblemSeverity.Note, ProblemPlace.Abilities, CharacterProblems.FixMarkChecked, new[] { ("mod", update.Name), ("checked", update.Checked), ("now", update.Now), ("range", update.Range ?? ""), ("outside", update.Outside ? "1" : "0") }, new[] { ("need", update.Id), ("mod", update.Name), ("now", update.Now) }));
			}
		}

		/// <summary>The keys the game's skill bar has, 1 to 5, one for each of its first slots.</summary>
		public const int SkillKeys = 5;

		/// <summary>How many skills a hero has to use at once at its highest level (the kit's SkillsToUse): its basic attack, each ability it always has that isn't always on (passive), and one for each level whose picks offer one that isn't; abilities neither the game nor the mod has aren't counted.</summary>
		public static int SkillsToUse(CharacterDraft draft, CharacterCheckContext context, Func<string, bool> known)
		{
			bool Active(string id) => !string.IsNullOrEmpty(id) && known(id) && !AlwaysOn(context, id);
			int count = Active(draft.BasicAttack) ? 1 : 0;
			count += draft.Skills().Where(id => id != draft.BasicAttack).Distinct().Count(Active);
			count += draft.Picks.Count(level => level.Any(Active));
			return count;
		}

		/// <summary>For each of its abilities (its basic attack, what it always has or its AI uses, its levels' choices), the animations it plays on it that its body can't play in a fight (one problem an ability: "animation" the first, "animations" all, a line each), with what the game does instead (AnimationInstead: it stands still when a cast or an activity is among them): an ability made for another unit's body (Bloom plays Bloom) on a body without it. Left out when the body's animations aren't known.</summary>
		private static void AbilityAnimations(CharacterDraft draft, CharacterCheckContext context, List<CharacterProblem> problems)
		{
			if (context.BodyPlays == null || context.AbilityJson == null)
			{
				return;
			}
			IEnumerable<string> abilities = new[] { draft.BasicAttack }.Concat(draft.Traits).Concat(draft.Picks.SelectMany(p => p)).Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal);
			foreach (string ability in abilities)
			{
				List<PlayedAnimation> lacking = CharacterAnimations.Of(ability, context.AbilityJson, context.ModifierJson).Where(a => !context.BodyPlays.Contains(a.Name)).ToList();
				if (lacking.Count == 0)
				{
					continue;
				}
				string name = Name(context, ability);
				string all = string.Join("\n", lacking.Select(a => a.Name));
				string instead = lacking.Any(a => AnimationInstead.For(a.Use) == AnimationInstead.Stands) ? AnimationInstead.Stands : AnimationInstead.Keeps;
				bool drawable = draft.Body.Kind != BodyKind.Game && draft.Body.Kind != BodyKind.Repaint && context.BodyNames != null && lacking.All(a => context.BodyNames.Contains(a.Name));
				problems.Add(Problem(CharacterProblems.AbilityAnimationMissing, ProblemSeverity.Warning, ProblemPlace.Abilities, CharacterProblems.FixAnimation, new[] { ("ability", ability), ("name", name), ("animation", lacking[0].Name), ("animations", all), ("instead", instead), ("drawable", drawable ? "1" : "0") }, new[] { ("ability", ability), ("name", name), ("animations", all) }));
			}
		}

		/// <summary>For each of its abilities, whether it makes the character impossible to aim at for the rest of a fight (CharacterFightStates: Bloom, once it is hit), so enemies leave it alone (a fight the AI plays on both sides may never end) or, for an enemy, the party can't finish it; a warning with when, and the fix that changes or takes out the ability. Left out when the abilities' JSON isn't known.</summary>
		private static void FightStates(CharacterDraft draft, CharacterCheckContext context, List<CharacterProblem> problems)
		{
			if (context.AbilityJson == null)
			{
				return;
			}
			IEnumerable<string> abilities = new[] { draft.BasicAttack }.Concat(draft.Traits).Concat(draft.Picks.SelectMany(p => p)).Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal);
			foreach (string ability in abilities)
			{
				string when = CharacterFightStates.UntargetableForGood(ability, context.AbilityJson, context.ModifierJson);
				if (when == null)
				{
					continue;
				}
				string name = Name(context, ability);
				string kind = draft.Kind == CharacterKind.Hero ? "hero" : "enemy";
				problems.Add(Problem(CharacterProblems.UntargetableForGood, ProblemSeverity.Warning, ProblemPlace.Abilities, CharacterProblems.FixAnimation, new[] { ("ability", ability), ("name", name), ("when", when), ("kind", kind) }, new[] { ("ability", ability), ("name", name) }));
			}
		}

		/// <summary>Whether an ability is always on (a trait, PASSIVE: never cast, so the game can't offer it as a basic attack or a level's choice), by the mod's flags, else another mod's, else the game's.</summary>
		public static bool AlwaysOn(CharacterCheckContext context, string abilityId)
		{
			if (string.IsNullOrEmpty(abilityId))
			{
				return false;
			}
			string behavior = context.ModAbilities.TryGetValue(abilityId, out string own) ? own : context.OtherBehaviors.TryGetValue(abilityId, out string other) ? other : context.Game?.AbilityBehavior(abilityId);
			return CharacterMoves.Passive(behavior);
		}

		/// <summary>An ability's name in English as the game words it, else as the other mod it comes from words it, else its id.</summary>
		private static string Name(CharacterCheckContext context, string abilityId)
		{
			string game = context.Game?.Text("SKILL_" + abilityId + "_NAME", CharacterText.English);
			if (game != null)
			{
				return game;
			}
			return context.OtherAbilities.TryGetValue(abilityId, out ThingSource from) && from.ModRoot != null && !context.ModAbilities.ContainsKey(abilityId) ? AbilityFiles.NameOf(from.ModRoot, abilityId, CharacterText.English) : abilityId;
		}

		private static void Ids(CharacterDraft draft, CharacterCheckContext context, List<CharacterProblem> problems)
		{
			foreach (string id in draft.LevelIds.Distinct())
			{
				if (context.Game?.Unit(id) != null)
				{
					problems.Add(Problem(CharacterProblems.IdTakenByGame, ProblemSeverity.Error, ProblemPlace.Name, CharacterProblems.FixRename, new[] { ("id", id) }));
				}
				else if (context.ModUnits.TryGetValue(id, out string file))
				{
					problems.Add(Problem(CharacterProblems.IdTakenInMod, ProblemSeverity.Error, ProblemPlace.Name, CharacterProblems.FixRename, new[] { ("id", id), ("file", file) }));
				}
			}
			if (!string.IsNullOrEmpty(draft.UniqueId) && context.Game != null && context.Game.HasUniqueId(draft.UniqueId) && !draft.LevelIds.Any(l => context.Game.Unit(l) != null))
			{
				problems.Add(Problem(CharacterProblems.IdTakenByGame, ProblemSeverity.Error, ProblemPlace.Name, CharacterProblems.FixRename, new[] { ("id", draft.UniqueId) }));
			}
		}

		private static void Hero(CharacterDraft draft, List<CharacterProblem> problems)
		{
			if (!draft.Roster.OnRoster)
			{
				problems.Add(Problem(CharacterProblems.NotOnRoster, ProblemSeverity.Note, ProblemPlace.Roster, CharacterProblems.FixRoster));
			}
			else if (draft.Roster.Locked && string.IsNullOrEmpty(draft.Roster.UnlockAchievement))
			{
				problems.Add(Problem(CharacterProblems.LockedForever, ProblemSeverity.Warning, ProblemPlace.Roster, CharacterProblems.FixUnlock));
			}
			if (!draft.PortraitsFromPose)
			{
				foreach (PortraitSlot slot in new[] { PortraitSlot.Mini, PortraitSlot.Big, PortraitSlot.Banner }.Where(s => !draft.Portraits.ContainsKey(s)))
				{
					string name = Slot(slot);
					problems.Add(Problem(CharacterProblems.NoPortrait, ProblemSeverity.Warning, ProblemPlace.Portraits, CharacterProblems.FixPortrait, new[] { ("slot", name) }, new[] { ("slot", name) }));
				}
			}
			if (string.IsNullOrWhiteSpace(draft.Lore.InEnglish))
			{
				problems.Add(Problem(CharacterProblems.NoLore, ProblemSeverity.Note, ProblemPlace.Lore, CharacterProblems.FixLore));
			}
		}

		/// <summary>A portrait slot's code, as problems name it (mini, big, banner, map, challenge, map_figure).</summary>
		public static string Slot(PortraitSlot slot)
		{
			return slot == PortraitSlot.MapFigure ? "map_figure" : slot.ToString().ToLowerInvariant();
		}

		private static CharacterStatRanges Ranges(ICharacterSource game, bool heroes)
		{
			if (game == null)
			{
				return null;
			}
			return CharacterStatRanges.Of(game, heroes ? game.Heroes : game.Enemies);
		}

		private static string Text(double value)
		{
			return CharacterJson.Number(CharacterStats.Round(value));
		}

		private static CharacterProblem Problem(string code, ProblemSeverity severity, ProblemPlace place, string fix, (string, string)[] values = null, (string, string)[] fixValues = null)
		{
			CharacterProblem problem = new CharacterProblem { Code = code, Severity = severity, Place = place, Fix = fix };
			foreach ((string name, string value) in values ?? new (string, string)[0])
			{
				problem.Values[name] = value;
			}
			foreach ((string name, string value) in fixValues ?? new (string, string)[0])
			{
				problem.FixValues[name] = value;
			}
			return problem;
		}
	}
}
