using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units.Abilities;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>One entry of the quick fight's "What happened": a heading (who did what) and its lines (what it did to each unit), whether it is about the fight as a whole (its start, a round, its end), and for an action the game's AI chose, its beat with the AI's reasoning (Why?).</summary>
	public sealed class FeedEntry
	{
		public string Heading;

		public List<string> Lines = new List<string>();

		public bool Fight;

		/// <summary>The beat it is about (-1: none).</summary>
		public int Beat = -1;

		/// <summary>For an action the game's AI chose, its beat (its reasoning in FightBeat.why: What happened's Why? shows it); else null.</summary>
		public FightBeat Why;
	}

	/// <summary>The names a quick fight shows: each unit's (the game's or the mod's words, the workbench character's English name; units of the same name numbered 1, 2, ...), each ability's and each status's, read from the fight's content.</summary>
	public sealed class QuickFightNames
	{
		private readonly Dictionary<int, string> units = new Dictionary<int, string>();

		private readonly Dictionary<string, string> abilities = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> statuses = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly Dictionary<string, bool> shown = new Dictionary<string, bool>(StringComparer.Ordinal);

		private readonly StudioContent content;

		private readonly Func<string, string> own;

		/// <summary>Names from a content, own giving a name for a unit id the program knows better (the workbench character's), or null.</summary>
		public QuickFightNames(StudioContent content, Func<string, string> own)
		{
			this.content = content;
			this.own = own;
		}

		/// <summary>The unit numbers shown for units that share a name (index to number), made by Name.</summary>
		public Dictionary<int, int> Numbers { get; } = new Dictionary<int, int>();

		/// <summary>Learns the units of a beat (names numbered when they repeat).</summary>
		public void Learn(IEnumerable<FightUnitState> states)
		{
			List<FightUnitState> all = states.ToList();
			Dictionary<int, string> plain = all.ToDictionary(s => s.index, s => Plain(s.unit));
			foreach (IGrouping<string, int> same in plain.GroupBy(p => p.Value, p => p.Key))
			{
				List<int> indices = same.OrderBy(i => i).ToList();
				for (int i = 0; i < indices.Count; i++)
				{
					if (indices.Count > 1)
					{
						Numbers[indices[i]] = i + 1;
						units[indices[i]] = StudioText.Get("quick_fight.unit_numbered", ("name", same.Key), ("number", i + 1));
					}
					else
					{
						Numbers.Remove(indices[i]);
						units[indices[i]] = same.Key;
					}
				}
			}
		}

		/// <summary>A unit's name by its index (its label's when not learned).</summary>
		public string Unit(int index, IEnumerable<FightUnitState> states = null)
		{
			if (units.TryGetValue(index, out string name))
			{
				return name;
			}
			FightUnitState state = states?.FirstOrDefault(s => s.index == index);
			return state != null ? Plain(state.unit) : StudioText.Get("quick_fight.someone");
		}

		/// <summary>A unit id's name: the program's own for it, else the game's or the mod's words, else the id.</summary>
		public string Plain(string unitId)
		{
			string mine = own?.Invoke(unitId);
			if (!string.IsNullOrEmpty(mine))
			{
				return mine;
			}
			CatalogueUnit unit = content?.Catalogue.Unit(unitId);
			string text = unit != null ? content.Catalogue.UnitName(unit) : null;
			return string.IsNullOrEmpty(text) ? unitId ?? "" : text;
		}

		/// <summary>Whether the game's fight shows a status at all: one of the game's own with neither an icon nor a title (a bomb's countdown, a mark one of its abilities reads) it never shows, so neither does the quick fight; a mod's always shows.</summary>
		public bool Shows(string modifier)
		{
			if (string.IsNullOrEmpty(modifier) || content == null)
			{
				return true;
			}
			if (!shown.TryGetValue(modifier, out bool shows))
			{
				shows = !Unseen(modifier);
				shown[modifier] = shows;
			}
			return shows;
		}

		private bool Unseen(string modifier)
		{
			try
			{
				string icon;
				using (content.Use())
				{
					icon = AbilitiesDefinitions.instance.ability_modifiers.TryGetValue(modifier, out Modifier found) ? found.Icon : null;
				}
				if (!string.IsNullOrEmpty(icon) || !string.IsNullOrEmpty(content.Catalogue.Text(GameStatusTitle(modifier))))
				{
					return false;
				}
				using (ContentSet.Use(StudioContent.Game))
				{
					return AbilitiesDefinitions.instance.ability_modifiers.ContainsKey(modifier);
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT can't tell whether the fight shows " + modifier + ": " + exception.Message);
				return false;
			}
		}

		/// <summary>An ability's name (the game's or the mod's words, else its id).</summary>
		public string Ability(string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return "";
			}
			if (!abilities.TryGetValue(id, out string name))
			{
				name = content == null ? id : WorkbenchAbilities.Name(content, id);
				abilities[id] = name;
			}
			return name;
		}

		/// <summary>A status's words: the game's own title for it (its COMBAT_MODIFIER_..._TITLE text, as its fight shows it), else the program's words for it (CastWords.StatusWords).</summary>
		public string Status(string modifier)
		{
			if (string.IsNullOrEmpty(modifier))
			{
				return "";
			}
			if (!statuses.TryGetValue(modifier, out string words))
			{
				words = content?.Catalogue.Text(GameStatusTitle(modifier));
				if (string.IsNullOrEmpty(words))
				{
					words = CastWords.StatusWords(modifier);
				}
				statuses[modifier] = words;
			}
			return words;
		}

		/// <summary>The game's text key of a status's title.</summary>
		public static string GameStatusTitle(string modifier)
		{
			return "COMBAT_MODIFIER_" + modifier + "_TITLE";
		}
	}

	/// <summary>A quick fight in words, in the language in use: each beat as a "What happened" entry (its start, a round, a unit's turn and what came with it, an action: the ability used and on whom, the walk, the end of the turn (the player's own only: the AI's units' next turn says it); then what it did to each unit: damage with armor and health, misses and dodges, statuses on and off, healing, defeats, units joining), its end and its summary, the player's turn and orders refused.</summary>
	public static partial class QuickFightWords
	{
		/// <summary>A beat's entry, or null when it has nothing to say (a turn of a unit the game leaves out of its turn order, a bomb counting down, with nothing under it).</summary>
		public static FeedEntry Entry(FightBeat beat, QuickFightNames names)
		{
			FeedEntry entry = new FeedEntry { Beat = beat.number };
			string Name(int index) => names.Unit(index, beat.units);
			switch (beat.kind)
			{
				case FightBeatKinds.Start:
					entry.Fight = true;
					entry.Heading = StudioText.Get("quick_fight.feed.start", ("side", StudioText.List(beat.units.Where(u => u.ally && !u.notInOrder).Select(u => Name(u.index)))), ("enemies", StudioText.List(beat.units.Where(u => !u.ally && !u.notInOrder).Select(u => Name(u.index)))));
					entry.Lines.AddRange(CueLines(beat, Name));
					return entry;
				case FightBeatKinds.Scene:
					entry.Fight = true;
					entry.Heading = SceneHeading(beat.scene);
					entry.Lines.AddRange(Lines(beat, names, Name));
					entry.Lines.AddRange(CueLines(beat, Name));
					return entry;
				case FightBeatKinds.Round:
					entry.Fight = true;
					int round = beat.Of(FightEventKinds.Round).Select(e => Mathf.RoundToInt(e.amount)).DefaultIfEmpty(beat.round + 1).Last();
					entry.Heading = StudioText.Get("quick_fight.feed.round", ("round", round));
					break;
				case FightBeatKinds.Turn:
					entry.Heading = StudioText.Get("quick_fight.feed.turn", ("unit", Name(beat.actor)));
					break;
				case FightBeatKinds.Tool:
				{
					FightEvent tool = beat.Of(FightEventKinds.Tool).FirstOrDefault();
					if (tool == null)
					{
						return null;
					}
					entry.Heading = StudioText.Get("quick_fight.feed.tool", ("what", ToolSaid(tool, names, Name)));
					FightBeat after = new FightBeat { number = beat.number, kind = beat.kind, units = beat.units, events = beat.events.Where(e => !Said(e, tool)).ToList() };
					entry.Lines.AddRange(Lines(after, names, Name));
					return entry;
				}
				case FightBeatKinds.Live:
					entry.Fight = true;
					entry.Heading = StudioText.Get("quick_fight.feed.live");
					foreach (FightEvent changed in beat.Of(FightEventKinds.Changed))
					{
						string what = changed.amount > 0.5f ? StudioText.Get("quick_fight.feed.changed", ("lost", Whole(changed.amount))) : StudioText.Get("quick_fight.feed.changed_whole");
						entry.Lines.Add(StudioText.Get("quick_fight.feed.line", ("who", Name(changed.unit)), ("what", what)));
					}
					if (entry.Lines.Count == 0)
					{
						entry.Lines.Add(StudioText.Get("quick_fight.feed.changed_none"));
					}
					return entry;
				default:
					if (beat.events.All(e => e.kind == FightEventKinds.TurnEnded || e.kind == FightEventKinds.Round) && !(beat.Unit(beat.actor)?.player ?? false) && (beat.cues == null || beat.cues.Count == 0))
					{
						return null;
					}
					entry.Heading = ActionHeading(beat, names, Name);
					entry.Why = beat.HasWhy ? beat : null;
					break;
			}
			entry.Lines.AddRange(Lines(beat, names, Name));
			entry.Lines.AddRange(CueLines(beat, Name));
			if (beat.kind == FightBeatKinds.Turn && entry.Lines.Count == 0)
			{
				return beat.Unit(beat.actor)?.notInOrder == true ? null : entry;
			}
			return entry.Heading == null && entry.Lines.Count == 0 ? null : entry;
		}

		/// <summary>What a tool did, in words ("Orc Warrior 1's health set to 3"; QuickFight's tools, FightTools).</summary>
		public static string ToolSaid(FightEvent tool, QuickFightNames names, Func<int, string> name)
		{
			string unit = tool.unit >= 0 ? name(tool.unit) : "";
			switch (tool.tool)
			{
				case FightTools.Refill:
					return StudioText.Get("quick_fight.tool.said.refill", ("unit", unit));
				case FightTools.Cooldowns:
					return StudioText.Get("quick_fight.tool.said.cooldowns", ("unit", unit));
				case FightTools.CooldownsAll:
					return StudioText.Get("quick_fight.tool.said.cooldowns_all");
				case FightTools.Health:
					return StudioText.Get("quick_fight.tool.said.health", ("unit", unit), ("health", Whole(tool.amount)));
				case FightTools.StatusOn:
					return tool.turns < 0 ? StudioText.Get("quick_fight.tool.said.status_on_good", ("status", names.Status(tool.status)), ("unit", unit)) : StudioText.Plural("quick_fight.tool.said.status_on", tool.turns, ("status", names.Status(tool.status)), ("unit", unit));
				case FightTools.StatusOff:
					return StudioText.Get("quick_fight.tool.said.status_off", ("status", names.Status(tool.status)), ("unit", unit));
				case FightTools.Level:
					return StudioText.Get("quick_fight.tool.said.level", ("unit", unit), ("level", Mathf.RoundToInt(tool.amount)));
				case FightTools.Add:
					return tool.turns == 1 ? StudioText.Get("quick_fight.tool.said.add_ally", ("unit", unit)) : StudioText.Get("quick_fight.tool.said.add_enemy", ("unit", unit));
				case FightTools.Remove:
					return StudioText.Get("quick_fight.tool.said.remove", ("unit", unit));
				case FightTools.RestartTurn:
					return StudioText.Get("quick_fight.tool.said.restart_turn", ("unit", unit));
				default:
					return tool.tool ?? "";
			}
		}

		/// <summary>Whether an event of a tool's beat is what the tool's own words say already (the tool event, its status on or off, the unit it added joining, the unit it took out leaving), left out of the beat's lines.</summary>
		private static bool Said(FightEvent e, FightEvent tool)
		{
			if (e == tool || e.kind == FightEventKinds.Tool)
			{
				return true;
			}
			if (e.unit != tool.unit)
			{
				return false;
			}
			switch (tool.tool)
			{
				case FightTools.StatusOn:
					return e.kind == FightEventKinds.StatusOn && e.status == tool.status;
				case FightTools.StatusOff:
					return e.kind == FightEventKinds.StatusOff && e.status == tool.status;
				case FightTools.Add:
					return e.kind == FightEventKinds.Joined;
				case FightTools.Remove:
					return e.kind == FightEventKinds.Left;
				default:
					return false;
			}
		}

		/// <summary>Why a tool can't be used, in words (FightToolRefusals), about a unit's name, a status's and a level.</summary>
		public static string ToolRefusal(string code, string unit = "", string status = "", int level = 0)
		{
			switch (code)
			{
				case FightToolRefusals.Over:
					return StudioText.Get("quick_fight.tools.why.over");
				case FightToolRefusals.NoUnit:
					return StudioText.Get("quick_fight.tools.why.no_unit");
				case FightToolRefusals.Defeated:
					return StudioText.Get("quick_fight.tools.why.defeated", ("unit", unit));
				case FightToolRefusals.UnknownStatus:
					return StudioText.Get("quick_fight.tools.why.unknown_status", ("status", status));
				case FightToolRefusals.NotOn:
					return StudioText.Get("quick_fight.tools.why.not_on", ("status", status), ("unit", unit));
				case FightToolRefusals.BadTurns:
					return StudioText.Get("quick_fight.tools.why.bad_turns");
				case FightToolRefusals.UnknownUnit:
					return StudioText.Get("quick_fight.tools.why.unknown_unit", ("unit", unit));
				case FightToolRefusals.OffBoard:
					return StudioText.Get("quick_fight.tools.why.off_board");
				case FightToolRefusals.Taken:
					return StudioText.Get("quick_fight.tools.why.taken");
				case FightToolRefusals.NoTurnStart:
					return StudioText.Get("quick_fight.tools.why.no_turn_start");
				case FightToolRefusals.Failed:
					return StudioText.Get("quick_fight.tools.why.failed");
				case FightToolRefusals.NoLevel:
					return StudioText.Get("quick_fight.tools.why.no_level", ("unit", unit), ("level", level));
				case FightToolRefusals.SameLevel:
					return StudioText.Get("quick_fight.tools.why.same_level", ("unit", unit), ("level", level));
				default:
					return code ?? "";
			}
		}

		private static string ActionHeading(FightBeat beat, QuickFightNames names, Func<int, string> name)
		{
			FightEvent used = beat.Of(FightEventKinds.Used).FirstOrDefault(e => e.unit == beat.actor) ?? beat.Of(FightEventKinds.Used).FirstOrDefault();
			if (used != null)
			{
				string ability = names.Ability(used.ability);
				if (used.other >= 0 && used.other != used.unit)
				{
					return StudioText.Get("quick_fight.feed.uses_on", ("unit", name(used.unit)), ("ability", ability), ("target", name(used.other)));
				}
				return StudioText.Get("quick_fight.feed.uses", ("unit", name(used.unit)), ("ability", ability));
			}
			int steps = beat.Of(FightEventKinds.Step).Count(e => e.unit == beat.actor);
			if (steps > 0)
			{
				return StudioText.Plural("quick_fight.feed.walks", steps, ("unit", name(beat.actor)));
			}
			if (beat.Of(FightEventKinds.TurnEnded).Any(e => e.unit == beat.actor))
			{
				return StudioText.Get("quick_fight.feed.ends_turn", ("unit", name(beat.actor)));
			}
			return StudioText.Get("quick_fight.feed.acts", ("unit", name(beat.actor)));
		}

		/// <summary>What a beat did to each unit, one line per unit in the order they were first touched: walks (other than the actor's lone walk), a turn skipped on the way to another's, damage (not to a unit whose damage the game hides: FightUnitState.hidesDamage), misses and dodges, healing, armor coming back as a turn starts, statuses on and off (those the fight shows: QuickFightNames.Shows), defeats, units joining.</summary>
		private static List<string> Lines(FightBeat beat, QuickFightNames names, Func<int, string> name)
		{
			List<string> lines = new List<string>();
			bool usedSomething = beat.Of(FightEventKinds.Used).Any();
			List<int> order = beat.events.Where(e => e.unit >= 0 && e.kind != FightEventKinds.Used && e.kind != FightEventKinds.TurnEnded && e.kind != FightEventKinds.Round).Select(e => e.unit).Distinct().ToList();
			foreach (int unit in order)
			{
				List<string> parts = new List<string>();
				List<FightEvent> mine = beat.events.Where(e => e.unit == unit).ToList();
				int steps = mine.Count(e => e.kind == FightEventKinds.Step);
				if (steps > 0 && (usedSomething || unit != beat.actor))
				{
					parts.Add(StudioText.Plural("quick_fight.feed.walked", steps));
				}
				if (mine.Any(e => e.kind == FightEventKinds.Joined))
				{
					parts.Add(StudioText.Get("quick_fight.feed.joined"));
				}
				if (mine.Any(e => e.kind == FightEventKinds.Skipped))
				{
					parts.Add(StudioText.Get("quick_fight.feed.skipped"));
				}
				foreach (FightEvent miss in mine.Where(e => e.kind == FightEventKinds.Missed || e.kind == FightEventKinds.Dodged))
				{
					parts.Add(miss.kind == FightEventKinds.Dodged ? StudioText.Get("quick_fight.feed.dodged") : StudioText.Get("quick_fight.feed.missed"));
				}
				FightUnitState state = beat.Unit(unit);
				List<FightEvent> hits = mine.Where(e => e.kind == FightEventKinds.Damage).ToList();
				if (hits.Count > 0 && !(state != null && state.hidesDamage))
				{
					float armor = hits.Sum(h => h.armorBroken);
					float health = hits.Sum(h => h.healthLost);
					FightUnitState after = beat.Unit(unit);
					string left = after == null ? "" : Whole(after.health);
					if (armor > 0.5f && health > 0.5f)
					{
						parts.Add(StudioText.Get("quick_fight.feed.damage_both", ("armour", Whole(armor)), ("health", Whole(health)), ("left", left)));
					}
					else if (armor > 0.5f)
					{
						parts.Add(StudioText.Get("quick_fight.feed.damage_armour", ("armour", Whole(armor)), ("left", after == null ? "" : Whole(after.armor))));
					}
					else if (health > 0.5f)
					{
						parts.Add(StudioText.Get("quick_fight.feed.damage_health", ("health", Whole(health)), ("left", left)));
					}
					else
					{
						parts.Add(StudioText.Get("quick_fight.feed.no_damage"));
					}
				}
				float healed = mine.Where(e => e.kind == FightEventKinds.Healed).Sum(e => e.amount);
				if (healed > 0.5f)
				{
					parts.Add(StudioText.Get("quick_fight.feed.healed", ("amount", Whole(healed))));
				}
				float armorBack = mine.Where(e => e.kind == FightEventKinds.ArmorBack).Sum(e => e.amount);
				if (armorBack > 0.5f)
				{
					FightUnitState now = beat.Unit(unit);
					parts.Add(StudioText.Get("quick_fight.feed.armor_back", ("armour", Whole(armorBack)), ("now", now == null ? "" : Whole(now.armor))));
				}
				foreach (FightEvent status in mine.Where(e => e.kind == FightEventKinds.StatusOn && names.Shows(e.status)))
				{
					parts.Add(status.turns > 0 ? StudioText.Plural("quick_fight.feed.status_on", status.turns, ("status", names.Status(status.status))) : StudioText.Get("quick_fight.feed.status_lasting", ("status", names.Status(status.status))));
				}
				foreach (FightEvent status in mine.Where(e => e.kind == FightEventKinds.StatusOff && names.Shows(e.status)))
				{
					parts.Add(StudioText.Get("quick_fight.feed.status_off", ("status", names.Status(status.status))));
				}
				if (mine.Any(e => e.kind == FightEventKinds.Died))
				{
					parts.Add(StudioText.Get("quick_fight.feed.defeated"));
				}
				if (mine.Any(e => e.kind == FightEventKinds.Left) && !mine.Any(e => e.kind == FightEventKinds.Died))
				{
					parts.Add(StudioText.Get("quick_fight.feed.left"));
				}
				if (parts.Count > 0)
				{
					lines.Add(StudioText.Get("quick_fight.feed.line", ("who", name(unit)), ("what", StudioText.List(parts))));
				}
			}
			return lines;
		}

		/// <summary>The fight's end as an entry: won, lost, a draw after the most rounds, stuck or failed (with why).</summary>
		public static FeedEntry End(QuickFight fight, QuickFightNames names)
		{
			FeedEntry entry = new FeedEntry { Fight = true };
			entry.Heading = Outcome(fight);
			if (fight.State == FightStates.Failed || fight.State == FightStates.Stuck)
			{
				entry.Lines.AddRange(fight.Problems.Take(4).Select(Problem));
			}
			return entry;
		}

		/// <summary>How the fight ended, in one sentence.</summary>
		public static string Outcome(QuickFight fight)
		{
			int rounds = fight.Summary?.rounds ?? fight.Round;
			switch (fight.State)
			{
				case FightStates.Won:
					return StudioText.Plural("quick_fight.end.won", rounds);
				case FightStates.Lost:
					return StudioText.Plural("quick_fight.end.lost", rounds);
				case FightStates.Draw:
					return StudioText.Plural("quick_fight.end.draw", fight.Setup.maxRounds);
				case FightStates.Stuck:
					return StudioText.Get("quick_fight.end.stuck");
				case FightStates.Failed:
					return StudioText.Get("quick_fight.end.failed");
				case FightStates.Left:
					return StudioText.Plural("quick_fight.end.left", rounds);
				default:
					return "";
			}
		}

		/// <summary>The banner's big word for how it ended.</summary>
		public static string Banner(string state)
		{
			switch (state)
			{
				case FightStates.Won:
					return StudioText.Get("quick_fight.banner.won");
				case FightStates.Lost:
					return StudioText.Get("quick_fight.banner.lost");
				case FightStates.Draw:
					return StudioText.Get("quick_fight.banner.draw");
				case FightStates.Left:
					return StudioText.Get("quick_fight.banner.left");
				default:
					return StudioText.Get("quick_fight.banner.stopped");
			}
		}

		/// <summary>A problem of the fight in words (the game's own words for its errors).</summary>
		public static string Problem(CastProblem problem)
		{
			switch (problem.code)
			{
				case CastProblems.UnknownUnit:
					return StudioText.Get("quick_fight.problem.unknown_unit", ("unit", problem.value));
				case CastProblems.UnknownAbility:
					return StudioText.Get("quick_fight.problem.unknown_ability", ("ability", problem.value));
				case FightProblems.OneSided:
					return StudioText.Get("quick_fight.problem.one_sided");
				case FightProblems.HexTaken:
					return StudioText.Get("quick_fight.problem.hex_taken", ("hex", problem.value));
				case CastProblems.OffTheBoard:
					return StudioText.Get("quick_fight.problem.off_the_board", ("hex", problem.value));
				case FightProblems.Encounter:
					return StudioText.Get("quick_fight.problem.encounter", ("why", problem.value));
				default:
					return StudioText.Get("quick_fight.problem.game", ("why", problem.value));
			}
		}

		/// <summary>One unit's line of the summary: dealt, taken, healed, defeated, and how it ended.</summary>
		public static string Tally(FightTally tally, QuickFightNames names)
		{
			List<string> parts = new List<string>
			{
				StudioText.Get("quick_fight.summary.dealt", ("amount", Whole(tally.dealt))),
				StudioText.Get("quick_fight.summary.taken", ("amount", Whole(tally.taken)))
			};
			if (tally.healed > 0.5f)
			{
				parts.Add(StudioText.Get("quick_fight.summary.healed", ("amount", Whole(tally.healed))));
			}
			if (tally.defeated > 0)
			{
				parts.Add(StudioText.Plural("quick_fight.summary.defeated", tally.defeated));
			}
			parts.Add(tally.down ? StudioText.Get("quick_fight.summary.down") : StudioText.Get("quick_fight.summary.standing"));
			return StudioText.Get("quick_fight.feed.line", ("who", names.Unit(tally.unit)), ("what", StudioText.List(parts)));
		}

		/// <summary>Why an order was refused, as a sentence: why not the unit aimed at (an index, -1: none), named, and what the ability is used on (card: the player's ability as its turn has it, null: not known).</summary>
		public static string Refusal(string code, string ability, QuickFightNames names, int target = -1, PlayerAbility card = null, string user = "")
		{
			string name = names.Ability(ability);
			string unit = target >= 0 ? names.Unit(target) : "";
			switch (code)
			{
				case FightRefusals.Defeated:
					return StudioText.Get("quick_fight.refused.defeated", ("ability", name), ("unit", unit));
				case FightRefusals.OnYourSide:
					return StudioText.Get("quick_fight.refused.on_your_side", ("ability", name), ("unit", unit));
				case FightRefusals.ItsUser:
					return StudioText.Get("quick_fight.refused.its_user", ("ability", name), ("unit", unit));
				case FightRefusals.AnEnemy:
					return StudioText.Get("quick_fight.refused.an_enemy", ("ability", name), ("unit", unit));
				case FightRefusals.NotTargetable:
					return StudioText.Get("quick_fight.refused.not_targetable", ("ability", name), ("unit", unit));
				case FightRefusals.LeftOut:
					return StudioText.Get("quick_fight.refused.left_out", ("ability", name), ("unit", unit));
				case FightRefusals.Taken:
					return StudioText.Get("quick_fight.refused.taken", ("ability", name));
				case FightRefusals.OnRock:
					return StudioText.Get("quick_fight.refused.on_rock", ("ability", name));
				case FightRefusals.RockInLine:
					return StudioText.Get("quick_fight.refused.rock_in_line", ("ability", name));
				case FightRefusals.NotYourTurn:
					return StudioText.Get("quick_fight.refused.not_your_turn");
				case FightRefusals.UnknownAbility:
					return StudioText.Get("quick_fight.refused.unknown_ability", ("ability", name));
				case FightRefusals.CannotUse:
					return card != null && (card.cooldown > 0 || card.tooFewActions) ? StudioText.Get("quick_fight.refused.cannot_use_why", ("ability", name), ("why", CardDetail(card))) : StudioText.Get("quick_fight.refused.cannot_use", ("ability", name));
				case FightRefusals.OutOfReach:
					return StudioText.Get("quick_fight.refused.out_of_reach", ("ability", name));
				case FightRefusals.WrongTarget:
					return card == null ? StudioText.Get("quick_fight.refused.wrong_target", ("ability", name)) : StudioText.Get("quick_fight.refused.wrong_target_on", ("ability", name), ("on", UsedOn(card, user)));
				case FightRefusals.CantReach:
					return StudioText.Get("quick_fight.refused.cant_reach", ("ability", name));
				case FightRefusals.HemmedIn:
					return StudioText.Get("quick_fight.refused.hemmed_in", ("ability", name), ("unit", unit));
				case FightRefusals.CantWalk:
					return StudioText.Get("quick_fight.refused.cant_walk");
				default:
					return StudioText.Get("quick_fight.refused.nothing_happened");
			}
		}

		/// <summary>What an ability of the player's is used on, in words: its user itself, a hex, an enemy, a unit of the user's side (the user too), or any unit.</summary>
		public static string UsedOn(PlayerAbility card, string user)
		{
			if (card.self)
			{
				return StudioText.Get("quick_fight.on.itself", ("unit", user));
			}
			if (!card.atUnit)
			{
				return StudioText.Get("quick_fight.on.hex");
			}
			switch ((TeamFilter)card.team)
			{
				case TeamFilter.TEAM_ENEMY:
					return StudioText.Get("quick_fight.on.enemy");
				case TeamFilter.TEAM_FRIENDLY:
					return StudioText.Get("quick_fight.on.your_side", ("unit", user));
				default:
					return StudioText.Get("quick_fight.on.any");
			}
		}

		/// <summary>How far an ability of the player's reaches, in words: next to its user for a melee one, else up to its cast range in hexes.</summary>
		public static string Reach(PlayerAbility card, string user)
		{
			return card.melee ? StudioText.Get("quick_fight.reach.next_to", ("unit", user)) : StudioText.Plural("quick_fight.reach.hexes", Math.Max(0, card.reach));
		}

		/// <summary>A card's tooltip: what the ability is used on and how far it reaches (its user using it on itself), and what it costs or why it can't be used now; for a melee one, that a click on a unit farther away walks up to it and a second click uses it, as the game's confirm does.</summary>
		public static string CardTip(PlayerAbility card, string name, string user)
		{
			string detail = CardDetail(card);
			if (card.self)
			{
				return StudioText.Get("quick_fight.card.tip_self", ("ability", name), ("unit", user), ("detail", detail));
			}
			string tip = StudioText.Get("quick_fight.card.tip", ("ability", name), ("on", UsedOn(card, user)), ("reach", Reach(card, user)), ("detail", detail));
			return card.melee && card.atUnit ? tip + " " + StudioText.Get("quick_fight.card.tip_walk_up", ("unit", user), ("ability", name)) : tip;
		}

		/// <summary>The status line's invitation on the player's turn with an ability picked: click what it is used on (an enemy, a unit of the user's side, any unit, its user itself) or an empty hex to walk there; for one aimed at a hex, a lit hex; for one resting or costing more actions than are left (still picked from a turn before), why not and to pick another card; just after a melee one's order walked the user up to a unit (walkedUpTo, its name), to click that unit again to use it.</summary>
		public static string Invite(PlayerAbility card, string name, string user, string walkedUpTo = null)
		{
			if (card == null)
			{
				return StudioText.Get("quick_fight.status.click_unit", ("on", StudioText.Get("quick_fight.on.any")), ("ability", name));
			}
			if (!card.usable)
			{
				return StudioText.Get("quick_fight.status.click_not_now", ("ability", name), ("why", CardDetail(card)));
			}
			if (walkedUpTo != null)
			{
				return StudioText.Get("quick_fight.status.click_again", ("target", walkedUpTo), ("ability", name));
			}
			if (card.self)
			{
				return StudioText.Get("quick_fight.status.click_self", ("unit", user), ("ability", name));
			}
			return !card.atUnit ? StudioText.Get("quick_fight.status.click_hex", ("ability", name)) : StudioText.Get("quick_fight.status.click_unit", ("on", UsedOn(card, user)), ("ability", name));
		}

		/// <summary>The status line while the pointer is on a unit a melee ability must walk up to first: a click walks the user up to it, and a second click uses the ability on it.</summary>
		public static string WalkUpFirst(string user, string target, string ability)
		{
			return StudioText.Get("quick_fight.status.walk_up_first", ("unit", user), ("target", target), ("ability", ability));
		}

		/// <summary>A card's second line: what an ability costs, or why it can't be used now.</summary>
		public static string CardDetail(PlayerAbility ability)
		{
			if (ability.cooldown > 0)
			{
				return StudioText.Plural("quick_fight.card.cooldown", ability.cooldown);
			}
			if (ability.tooFewActions)
			{
				return StudioText.Get("quick_fight.card.too_few_actions");
			}
			if (!ability.usable)
			{
				return StudioText.Get("quick_fight.card.not_now");
			}
			return ability.cost <= 0 ? StudioText.Get("quick_fight.card.free") : StudioText.Plural("quick_fight.card.cost", ability.cost);
		}

		/// <summary>A number as a whole one.</summary>
		public static string Whole(float value)
		{
			return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);
		}

		/// <summary>What hovering a unit's portrait in the turn order says, a line each: its name, side and who plays it; its health and armor; its statuses (those the fight shows) with the turns they have left; its abilities cooling down with the turns before each is ready; and what a click offers (or that it is its turn now).</summary>
		public static string PortraitTip(FightUnitState unit, QuickFightNames names, bool byHand, bool now, IEnumerable<FightUnitState> units)
		{
			List<string> lines = new List<string>
			{
				StudioText.Get("quick_fight.bar.tip_head", ("name", names.Unit(unit.index, units)), ("side", unit.ally ? StudioText.Get("quick_fight.bar.side_yours") : StudioText.Get("quick_fight.bar.side_enemy")), ("who", byHand ? StudioText.Get("quick_fight.bar.by_hand") : StudioText.Get("quick_fight.bar.by_ai"))),
				StudioText.Get("quick_fight.bar.tip_stats", ("health", Whole(unit.health)), ("most", Whole(unit.healthMax)), ("armour", Whole(unit.armor)), ("armourMost", Whole(unit.armorMax)))
			};
			List<string> statuses = new List<string>();
			for (int i = 0; i < unit.statuses.Count; i++)
			{
				if (!names.Shows(unit.statuses[i]))
				{
					continue;
				}
				int turns = i < unit.statusTurns.Count ? unit.statusTurns[i] : 0;
				statuses.Add(turns > 0 ? StudioText.Plural("quick_fight.bar.status_turns", turns, ("status", names.Status(unit.statuses[i]))) : turns < 0 ? StudioText.Get("quick_fight.bar.status_for_good", ("status", names.Status(unit.statuses[i]))) : names.Status(unit.statuses[i]));
			}
			lines.Add(statuses.Count > 0 ? StudioText.Get("quick_fight.bar.tip_statuses", ("statuses", StudioText.List(statuses))) : StudioText.Get("quick_fight.bar.tip_no_statuses"));
			List<string> cooling = new List<string>();
			for (int i = 0; i < (unit.cooldowns?.Count ?? 0); i++)
			{
				int turns = i < unit.cooldownTurns.Count ? unit.cooldownTurns[i] : 1;
				cooling.Add(StudioText.Plural("quick_fight.bar.cooldown", turns, ("ability", names.Ability(unit.cooldowns[i]))));
			}
			lines.Add(cooling.Count > 0 ? StudioText.Get("quick_fight.bar.tip_cooldowns", ("abilities", StudioText.List(cooling))) : StudioText.Get("quick_fight.bar.tip_ready"));
			lines.Add(now ? StudioText.Get("quick_fight.bar.tip_now") : StudioText.Get("quick_fight.bar.tip_click"));
			return string.Join("\n", lines);
		}

		private static readonly System.Text.RegularExpressions.Regex Sprites = new System.Text.RegularExpressions.Regex("<sprite[^>]*>|\\{icon#[^}]*\\}");

		/// <summary>An ability's description for the action bar's tooltip: the game's tooltip text (PlayerAbility.tipText: its values filled for its user, as its fight's skill bar shows it), its pictures left out and its style tags in colours (TooltipText.Styled); while PlainPictures is on, a game ability's a plain stand-in (plain); else, when its text has no description, Mod Studio's words for what it is (hint), or that it has none.</summary>
		public static string Description(PlayerAbility card, string name, bool plain, string hint)
		{
			string text = card?.tipText;
			if (string.IsNullOrWhiteSpace(text))
			{
				return string.IsNullOrWhiteSpace(hint) ? StudioText.Get("quick_fight.bar.tip_no_words") : StudioText.Sentence(hint);
			}
			string clean = Texts.TooltipText.Styled(Sprites.Replace(text, "")).Trim();
			return plain ? PlainPictures.Description(clean, name) : clean;
		}

		/// <summary>The turns an ability rests after use as the game's tooltip says it (its skill_COOLDOWN line, a number), or 0.</summary>
		public static int CooldownTurns(PlayerAbility card)
		{
			return card != null && int.TryParse((card.tipCooldown ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int turns) ? Math.Max(0, turns) : 0;
		}

		/// <summary>The action bar's tooltip for an ability, a part a paragraph: its name (with its key, 1 to 5, when it has one), its description (Description), how long it rests after use (the game's cooldown), and what it is used on, how far it reaches and what it costs or why it can't be used now (CardTip).</summary>
		public static string AbilityTip(PlayerAbility card, string name, string user, int key, string description)
		{
			List<string> parts = new List<string>
			{
				key > 0 ? StudioText.Get("quick_fight.bar.tip_title_key", ("ability", name), ("key", key)) : StudioText.Get("quick_fight.bar.tip_title", ("ability", name))
			};
			if (!string.IsNullOrWhiteSpace(description))
			{
				parts.Add(description);
			}
			int rests = CooldownTurns(card);
			if (rests > 0)
			{
				parts.Add(StudioText.Plural("quick_fight.bar.tip_cooldown", rests));
			}
			parts.Add(CardTip(card, name, user));
			return string.Join("\n\n", parts);
		}

		/// <summary>The tooltip of an ability that can't be used now: why not first (CardDetail, as a sentence), then its tooltip.</summary>
		public static string WhyNotTip(PlayerAbility card, string tip)
		{
			return StudioText.Sentence(CardDetail(card)) + "\n\n" + tip;
		}

		/// <summary>A share from 0 to 1 as a whole percent.</summary>
		public static string Percent(float share)
		{
			return Mathf.RoundToInt(Mathf.Clamp01(share) * 100f).ToString(CultureInfo.InvariantCulture);
		}

		/// <summary>The chip over a unit an aimed ability would touch (QuickFight.Preview): its damage (armor and health together, a range when the rolls change it) or healing on the first line, then the part of it its armor takes, whether it is defeated, the statuses it puts on (status: a status's name, null for one the fight doesn't show), and for the unit aimed at the chance to miss and to be dodged (chance: hit and dodge, hit -1 for an ability that always hits); rich text.</summary>
		public static string PreviewChip(UnitPreview unit, (float hit, float dodge)? chance, Func<string, string> status = null)
		{
			List<string> big = new List<string>();
			if (unit.DamageMost > 0.001f)
			{
				big.Add(Mathf.Approximately(unit.DamageLeast, unit.DamageMost) ? StudioText.Get("quick_fight.preview.damage", ("amount", Whole(unit.DamageMost))) : StudioText.Get("quick_fight.preview.damage_range", ("least", Whole(unit.DamageLeast)), ("most", Whole(unit.DamageMost))));
			}
			if (unit.healMost > 0.001f)
			{
				big.Add(Mathf.Approximately(unit.healLeast, unit.healMost) ? StudioText.Get("quick_fight.preview.heal", ("amount", Whole(unit.healMost))) : StudioText.Get("quick_fight.preview.heal_range", ("least", Whole(unit.healLeast)), ("most", Whole(unit.healMost))));
			}
			List<string> small = new List<string>();
			if (unit.armorMost > 0.001f)
			{
				small.Add(Mathf.Approximately(unit.armorLeast, unit.armorMost) ? StudioText.Get("quick_fight.preview.armour", ("amount", Whole(unit.armorMost))) : StudioText.Get("quick_fight.preview.armour_range", ("least", Whole(unit.armorLeast)), ("most", Whole(unit.armorMost))));
			}
			if (unit.defeatedSometimes)
			{
				small.Add(unit.defeatedAlways ? StudioText.Get("quick_fight.preview.defeated") : StudioText.Get("quick_fight.preview.maybe_defeated"));
			}
			foreach (string named in (unit.statuses ?? new List<string>()).Select(s => status?.Invoke(s)).Where(n => !string.IsNullOrEmpty(n)))
			{
				small.Add(StudioText.Get("quick_fight.preview.status_put", ("status", named)));
			}
			small.AddRange(Chances(chance, false));
			string first = string.Join(" ", big);
			if (big.Count == 0 && small.Count > 0)
			{
				return string.Join(", ", small);
			}
			return small.Count == 0 ? first : first + "\n<size=75%>" + string.Join(", ", small) + "</size>";
		}

		/// <summary>The chance to miss and to be dodged, in words (chance: hit and dodge, hit -1 for an ability that always hits), each only when there is one: short for a chip, as a clause for a sentence.</summary>
		private static IEnumerable<string> Chances((float hit, float dodge)? chance, bool sentence)
		{
			if (!chance.HasValue)
			{
				yield break;
			}
			if (chance.Value.hit >= 0f && chance.Value.hit < 0.995f)
			{
				string miss = Percent(1f - chance.Value.hit);
				yield return sentence ? StudioText.Get("quick_fight.preview.chance_miss", ("percent", miss)) : StudioText.Get("quick_fight.preview.miss", ("percent", miss));
			}
			if (chance.Value.dodge > 0.005f)
			{
				string dodge = Percent(chance.Value.dodge);
				yield return sentence ? StudioText.Get("quick_fight.preview.chance_dodge", ("percent", dodge)) : StudioText.Get("quick_fight.preview.dodge", ("percent", dodge));
			}
		}

		/// <summary>The status line's sentence for an aimed ability's preview: what it does to each unit (damage, a range when the rolls change it; healing; defeats; the statuses it puts on) and its chance to miss or be dodged, or that it does neither damage nor healing.</summary>
		public static string PreviewSentence(FightPreview preview, string ability, QuickFightNames names, (float hit, float dodge)? chance)
		{
			List<string> effects = new List<string>();
			foreach (UnitPreview unit in preview.units)
			{
				string who = names.Unit(unit.unit);
				if (unit.DamageMost > 0.001f)
				{
					effects.Add(Mathf.Approximately(unit.DamageLeast, unit.DamageMost) ? StudioText.Get("quick_fight.preview.takes", ("unit", who), ("amount", Whole(unit.DamageMost))) : StudioText.Get("quick_fight.preview.takes_range", ("unit", who), ("least", Whole(unit.DamageLeast)), ("most", Whole(unit.DamageMost))));
				}
				if (unit.healMost > 0.001f)
				{
					effects.Add(Mathf.Approximately(unit.healLeast, unit.healMost) ? StudioText.Get("quick_fight.preview.heals", ("unit", who), ("amount", Whole(unit.healMost))) : StudioText.Get("quick_fight.preview.heals_range", ("unit", who), ("least", Whole(unit.healLeast)), ("most", Whole(unit.healMost))));
				}
				if (unit.defeatedSometimes)
				{
					effects.Add(unit.defeatedAlways ? StudioText.Get("quick_fight.preview.defeats", ("unit", who)) : StudioText.Get("quick_fight.preview.maybe_defeats", ("unit", who)));
				}
				foreach (string status in (unit.statuses ?? new List<string>()).Where(names.Shows))
				{
					effects.Add(StudioText.Get("quick_fight.preview.gains", ("unit", who), ("status", names.Status(status))));
				}
			}
			effects.AddRange(Chances(chance, true));
			return effects.Count == 0 ? StudioText.Get("quick_fight.preview.nothing", ("ability", ability)) : StudioText.Get("quick_fight.preview.status", ("ability", ability), ("effects", StudioText.List(effects)));
		}

		/// <summary>The status line while the pointer is on a hex a walk reaches: how many hexes of its walk the click spends and how many are left after it.</summary>
		public static string PathSentence(WalkPath walk, string unit)
		{
			return StudioText.Plural("quick_fight.path.status", walk.Cost, ("unit", unit), ("left", Math.Max(0, walk.walkLeft - walk.Cost)));
		}

		/// <summary>The chip on the hex a walk ends on: the hexes of walk it costs.</summary>
		public static string PathChip(WalkPath walk)
		{
			return StudioText.Plural("quick_fight.path.chip", walk.Cost);
		}

		/// <summary>Why the fight can't head for a unit's turn (FightJumps), as a sentence naming the unit.</summary>
		public static string JumpRefusal(string code, string unit)
		{
			switch (code)
			{
				case FightJumps.ItsTurn:
					return StudioText.Get("quick_fight.refused.jump_its_turn", ("unit", unit));
				case FightJumps.Defeated:
					return StudioText.Get("quick_fight.refused.jump_defeated", ("unit", unit));
				case FightJumps.NotInOrder:
					return StudioText.Get("quick_fight.refused.jump_not_in_order", ("unit", unit));
				default:
					return StudioText.Get("quick_fight.why.over");
			}
		}
	}
}
