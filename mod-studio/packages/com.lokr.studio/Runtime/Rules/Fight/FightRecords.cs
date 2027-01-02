using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>One unit of a quick fight as it is set up: its unit definition id, its side, the hex it starts on, whether the player plays it (else the game's AI does), and the abilities it fights with (null: its definition's own; otherwise these replace its skills, its default attack kept).</summary>
	[Serializable]
	public sealed class FightMember
	{
		/// <summary>The unit definition id.</summary>
		public string unit;

		/// <summary>On the player's side (else the enemies').</summary>
		public bool ally;

		/// <summary>The hex it starts on.</summary>
		public BoardHex hex;

		/// <summary>Played by the player (else by the game's AI).</summary>
		public bool player;

		/// <summary>Its skills in place of its definition's (null: its own).</summary>
		public List<string> skills;

		/// <summary>A member of this unit on this hex.</summary>
		public static FightMember Of(string unit, int column, int row, bool ally, bool player = false, List<string> skills = null)
		{
			return new FightMember { unit = unit, hex = new BoardHex(column, row), ally = ally, player = player, skills = skills };
		}
	}

	/// <summary>A member of the party of a fight on its battlefield (FightSetup.encounter): the unit asked for, its level, the ability it learns at each level where one is picked (the game's default elsewhere), an ability given to it besides (the ability being made), and whether the player plays it (else the game's AI).</summary>
	[Serializable]
	public sealed class FightPartyMember
	{
		public string unit;

		public int level = 1;

		public Dictionary<int, string> picks = new Dictionary<int, string>();

		public string given;

		public bool player;

		/// <summary>A copy to change apart from it.</summary>
		public FightPartyMember Copy()
		{
			return new FightPartyMember { unit = unit, level = level, picks = new Dictionary<int, string>(picks ?? new Dictionary<int, string>()), given = given, player = player };
		}
	}

	/// <summary>A quick fight to play: its units, its rocks, the seed of every chance, the most rounds before it stops as a draw, and whether the game's AI plays the player's units too; or, with an encounter, that fight on its battlefield by the game's own fight code (its rooms, its spawns, rules, events, scripts and cutscenes, the party placed on its hero spawns), members and rocks left out.</summary>
	[Serializable]
	public sealed class FightSetup
	{
		/// <summary>The units, the player's side and the enemies.</summary>
		public List<FightMember> members = new List<FightMember>();

		/// <summary>The encounter played on its battlefield (null: the rules' board with members).</summary>
		public string encounter;

		/// <summary>The rooms played after it, in order (its own stages come after each as the game adds them).</summary>
		public List<string> rooms = new List<string>();

		/// <summary>The party of a fight on its battlefield, the legend first.</summary>
		public List<FightPartyMember> party = new List<FightPartyMember>();

		/// <summary>Encounter files played instead of the content's, by encounter (JSON text: an unsaved fight).</summary>
		public Dictionary<string, string> scripts = new Dictionary<string, string>();

		/// <summary>A walk round a battlefield: its fight's rules left out, so it never ends by itself (Walk around it).</summary>
		public bool walkAround;

		/// <summary>Whether it is a fight on an encounter's battlefield.</summary>
		public bool OnBattlefield => !string.IsNullOrEmpty(encounter);

		/// <summary>Hexes rocks take (the fight's obstacles: no one stands, walks or is pushed onto them, and they stop shots and lines).</summary>
		public List<BoardHex> rocks = new List<BoardHex>();

		/// <summary>The seed of every chance (hits, dodges, initiative, the AI's picks).</summary>
		public int seed = 4242;

		/// <summary>The most rounds played; the fight stops as a draw after them.</summary>
		public int maxRounds = 30;

		/// <summary>The game's AI plays the player's units too.</summary>
		public bool aiPlaysPlayer;

		/// <summary>A copy to change apart from it.</summary>
		public FightSetup Copy()
		{
			return new FightSetup
			{
				seed = seed,
				maxRounds = maxRounds,
				aiPlaysPlayer = aiPlaysPlayer,
				rocks = (rocks ?? new List<BoardHex>()).ToList(),
				members = members.Select(m => new FightMember { unit = m.unit, ally = m.ally, hex = m.hex, player = m.player, skills = m.skills?.ToList() }).ToList(),
				encounter = encounter,
				walkAround = walkAround,
				rooms = (rooms ?? new List<string>()).ToList(),
				party = (party ?? new List<FightPartyMember>()).Select(p => p.Copy()).ToList(),
				scripts = new Dictionary<string, string>(scripts ?? new Dictionary<string, string>())
			};
		}
	}

	/// <summary>How a quick fight stands, as codes.</summary>
	public static class FightStates
	{
		/// <summary>It goes on: Advance plays more.</summary>
		public const string Playing = "playing";

		/// <summary>It waits for the player to act with its unit (PlayerTurn).</summary>
		public const string Waiting = "waiting";

		/// <summary>The player's side won.</summary>
		public const string Won = "won";

		/// <summary>The player's side lost.</summary>
		public const string Lost = "lost";

		/// <summary>The most rounds were played with both sides standing.</summary>
		public const string Draw = "draw";

		/// <summary>It stopped going forward (nothing happened for too long; Stall says who was acting).</summary>
		public const string Stuck = "stuck";

		/// <summary>It couldn't be set up or the game's code threw (Problems say why).</summary>
		public const string Failed = "failed";

		/// <summary>A fight on its battlefield ended by its script leaving it (the party sent on to the map without a win or a loss).</summary>
		public const string Left = "left";

		/// <summary>Whether a state is an end (won, lost, a draw, stuck or failed).</summary>
		public static bool Over(string state)
		{
			return state != Playing && state != Waiting;
		}
	}

	/// <summary>The kinds of a beat of a quick fight, as codes.</summary>
	public static class FightBeatKinds
	{
		/// <summary>A unit's turn starts (and what happens as it does: burns, armor coming back).</summary>
		public const string Turn = "turn";

		/// <summary>One action of the unit whose turn it is (an ability, a walk, the end of its turn), and what followed.</summary>
		public const string Action = "action";

		/// <summary>The fight's start: the units standing where they start.</summary>
		public const string Start = "start";

		/// <summary>The end of a round (the round marker's turn), and what happens as the next starts.</summary>
		public const string Round = "round";

		/// <summary>A testing tool used on the fight (QuickFight's tools: its tool event says which, and what it did), played at once.</summary>
		public const string Tool = "tool";

		/// <summary>A change made in the program applied to the fight in place (QuickFight.Refresh: a changed event for each unit that took it), played at once.</summary>
		public const string Live = "live";

		/// <summary>A cutscene of a fight on its battlefield (its script's cinematic: the fight's start, an event's steps), from its start up to the next beat (FightBeat.scene names it; its cues say what it showed).</summary>
		public const string Scene = "scene";
	}

	/// <summary>The kinds of cue a fight on its battlefield records (what its cutscenes showed, by the game's own calls to the fight's cinematic presenter, and what its script did), as codes.</summary>
	public static class FightCueKinds
	{
		/// <summary>A unit said something in a balloon over it (unit, text, seconds).</summary>
		public const string Comment = "comment";

		/// <summary>The camera looked at points (points, seconds).</summary>
		public const string Camera = "camera";

		/// <summary>The camera zoomed (name: the game's kind of zoom).</summary>
		public const string Zoom = "zoom";

		/// <summary>The camera shook (seconds).</summary>
		public const string Shake = "shake";

		/// <summary>A dialog was shown (name: its id; unit: who says its first line, text: that line; state: the replies taken, joined by ", ").</summary>
		public const string Dialog = "dialog";

		/// <summary>A comic was shown (name).</summary>
		public const string Comic = "comic";

		/// <summary>A notification was shown (name).</summary>
		public const string Notification = "notification";

		/// <summary>Music started (name: the track), or stopped (name empty).</summary>
		public const string Music = "music";

		/// <summary>An effect was shown (name; unit, or points: where; the beat's looks show it).</summary>
		public const string Effect = "effect";

		/// <summary>A piece of the battlefield's scenery changed (name: its id; state: the step's show, hide, play or state; text: the look switched to).</summary>
		public const string Scenery = "scenery";

		/// <summary>A piece or picture was spawned (name; state: its id; points: where).</summary>
		public const string Piece = "piece";

		/// <summary>The "Fight!" sign showed.</summary>
		public const string FightSign = "fight_sign";

		/// <summary>The victory screen showed (or, with name "defeat", the defeat screen).</summary>
		public const string Screen = "screen";

		/// <summary>An event handler of the script played (name: as the game lists it).</summary>
		public const string Handler = "handler";

		/// <summary>A step was skipped for naming a role no unit has this fight (name: the step and the role, as the game says it).</summary>
		public const string Absent = "absent";

		/// <summary>The party went on to another room (amount: its number from 1; name: its battlefield).</summary>
		public const string Room = "room";
	}

	/// <summary>One thing a fight on its battlefield's cutscene showed or its script did (FightCueKinds), when (game frames from the beat's start), the unit it is over (an index into the fight's units, or -1), its words, how long it lasts (game seconds), a name, a state and the points of the fight's world it is at.</summary>
	[Serializable]
	public sealed class FightCue
	{
		public string kind;

		public int frame;

		public int unit = -1;

		public string text;

		public float seconds;

		public string name;

		public string state;

		public int amount;

		public List<Vector2> points = new List<Vector2>();

		/// <summary>The cue as one line, for logs and tests.</summary>
		public override string ToString()
		{
			return kind + (string.IsNullOrEmpty(name) ? "" : " " + name) + (unit >= 0 ? " unit " + unit : "") + (string.IsNullOrEmpty(text) ? "" : " \"" + text + "\"") + (string.IsNullOrEmpty(state) ? "" : " [" + state + "]") + " @" + frame;
		}
	}

	/// <summary>The kinds of event a beat records, as codes.</summary>
	public static class FightEventKinds
	{
		/// <summary>A unit used an ability (ability; other: its first target, or -1; hex: what it was aimed at).</summary>
		public const string Used = "used";

		/// <summary>A unit walked into a hex (hex).</summary>
		public const string Step = "step";

		/// <summary>A unit took damage (amount before armor, healthLost, armorBroken, damageType; other: who dealt it, or -1).</summary>
		public const string Damage = "damage";

		/// <summary>A unit was healed (amount).</summary>
		public const string Healed = "healed";

		/// <summary>A unit's armor came back as a turn started (amount: how much it rose; the beat's units have what it has after).</summary>
		public const string ArmorBack = "armor_back";

		/// <summary>An attack on a unit missed (other: the attacker).</summary>
		public const string Missed = "missed";

		/// <summary>A unit dodged an attack (other: the attacker).</summary>
		public const string Dodged = "dodged";

		/// <summary>A status went on a unit (status, turns; other: who put it on, or -1).</summary>
		public const string StatusOn = "status_on";

		/// <summary>A status came off a unit (status).</summary>
		public const string StatusOff = "status_off";

		/// <summary>A unit died (other: who dealt the last damage, or -1).</summary>
		public const string Died = "died";

		/// <summary>A unit joined the fight (a summon; hex).</summary>
		public const string Joined = "joined";

		/// <summary>A unit left the fight.</summary>
		public const string Left = "left";

		/// <summary>A unit's turn ended.</summary>
		public const string TurnEnded = "turn_ended";

		/// <summary>A unit's turn was skipped, passed at once on the way to another unit's turn (QuickFight.JumpTo): its statuses and burns still ticked.</summary>
		public const string Skipped = "skipped";

		/// <summary>A new round started (amount: its number).</summary>
		public const string Round = "round";

		/// <summary>A testing tool was used (tool: which, FightTools; unit: the unit it was used on, or -1 for the whole fight; amount, status and turns: what it set).</summary>
		public const string Tool = "tool";

		/// <summary>A unit took a change made in the program in place (status: its unit id before when that changed; amount: the health it has lost, kept).</summary>
		public const string Changed = "changed";
	}

	/// <summary>One thing that happened in a beat: its kind (FightEventKinds), when (game frames from the beat's start, 60 a second), the unit it happened to (an index into the fight's units), another unit it involves (or -1), an ability or status id, numbers and a hex.</summary>
	[Serializable]
	public sealed class FightEvent
	{
		public string kind;

		public int frame;

		public int unit = -1;

		public int other = -1;

		public string ability;

		public string status;

		public int turns;

		public float amount;

		public float healthLost;

		public float armorBroken;

		public string damageType;

		public BoardHex hex;

		public bool hasHex;

		/// <summary>For a tool event, which tool (FightTools).</summary>
		public string tool;
	}

	/// <summary>A unit of a quick fight as it stands at the end of a beat: its index, label (its id, with #2, #3 for later units of the same id), unit id, side and who plays it, hex, health and armor (and their most), actions left, its statuses (non-passive modifiers, with turns left), whether it is dead or has left, and what of it the game's fight doesn't show (its states NO_LIFEBAR, HIDE_DAMAGE, NOT_IN_INITIATIVE_BAR: a bomb a hero throws, say).</summary>
	[Serializable]
	public sealed class FightUnitState
	{
		public int index;

		public string label;

		public string unit;

		public bool ally;

		public bool player;

		public BoardHex hex;

		public float health;

		public float healthMax;

		public float armor;

		public float armorMax;

		public float actions;

		public bool dead;

		public bool gone;

		public List<string> statuses = new List<string>();

		public List<int> statusTurns = new List<int>();

		/// <summary>The game draws no health bar over it (NO_LIFEBAR).</summary>
		public bool noBar;

		/// <summary>The game shows no number for the damage it takes (HIDE_DAMAGE).</summary>
		public bool hidesDamage;

		/// <summary>The game leaves it out of the turn order (NOT_IN_INITIATIVE_BAR).</summary>
		public bool notInOrder;

		/// <summary>Its abilities still cooling down (ids), each with the turns left before it can be used again (cooldownTurns).</summary>
		public List<string> cooldowns = new List<string>();

		public List<int> cooldownTurns = new List<int>();

		/// <summary>A copy, so a later beat's state doesn't change an earlier one's.</summary>
		public FightUnitState Copy()
		{
			FightUnitState copy = (FightUnitState)MemberwiseClone();
			copy.statuses = statuses.ToList();
			copy.statusTurns = statusTurns.ToList();
			copy.cooldowns = (cooldowns ?? new List<string>()).ToList();
			copy.cooldownTurns = (cooldownTurns ?? new List<int>()).ToList();
			return copy;
		}
	}

	/// <summary>One beat of a quick fight, the part the stage plays as one piece: its kind (FightBeatKinds), the unit acting (an index, -1 for the start), the round, its events in time order, how long it took (game frames), the units as they stand at its end, with the turn order from the unit whose turn it is, the looks the fight showed in it (effects and projectiles), and for an action the game's AI chose, why.</summary>
	[Serializable]
	public sealed class FightBeat
	{
		public int number;

		public string kind;

		public int actor = -1;

		public int round;

		public int frames;

		public List<FightEvent> events = new List<FightEvent>();

		public List<FightUnitState> units = new List<FightUnitState>();

		public List<int> order = new List<int>();

		/// <summary>How many of order's units play before the round ends (the round marker's place in the turn order; order's count when the marker comes after them all).</summary>
		public int roundEnd = -1;

		/// <summary>The sounds the fight asked for in it, in order (LookRecorder: a sound's frame counts from the beat's start).</summary>
		public List<SoundRecord> sounds = new List<SoundRecord>();

		/// <summary>The effects and projectiles the fight showed in it, in order (LookRecorder: a look's frame counts from the beat's start, its unit is the fight's label for it).</summary>
		public List<LookRecord> looks = new List<LookRecord>();

		/// <summary>What the fight on its battlefield's cutscenes showed and its script did in it, in order (FightCue).</summary>
		public List<FightCue> cues = new List<FightCue>();

		/// <summary>For a cutscene's beat (FightBeatKinds.Scene), the cutscene's name as the game runs it.</summary>
		public string scene;

		/// <summary>The room the beat is in (0: the first).</summary>
		public int room;

		/// <summary>For an action the game's AI chose: its reasoning as it decided (AiFight.Decision: every option it weighed with its score and parts, the one picked, what it didn't weigh and why), units named by their labels; null (or empty: no options) for any other beat.</summary>
		public Lokr.Studio.Ai.AiDecision why;

		/// <summary>Whether the game's AI chose it, with its reasoning kept (why).</summary>
		public bool HasWhy => why != null && why.options != null && why.options.Count > 0;

		/// <summary>The events of a kind.</summary>
		public IEnumerable<FightEvent> Of(string kind)
		{
			return events.Where(e => e.kind == kind);
		}

		/// <summary>A unit's state at the beat's end, or null.</summary>
		public FightUnitState Unit(int index)
		{
			return units.FirstOrDefault(u => u.index == index);
		}
	}

	/// <summary>What a unit did and took over a whole quick fight: damage dealt and taken (health lost and armor broken, as the game's damage events give them), healing done to it, units it defeated, its turns, and whether it was defeated.</summary>
	[Serializable]
	public sealed class FightTally
	{
		public int unit;

		public string label;

		public bool ally;

		public float dealt;

		public float taken;

		public float healed;

		public int defeated;

		public int turns;

		public int abilities;

		public bool down;
	}

	/// <summary>A quick fight's end: how it ended (FightStates), the rounds played, the beats and the game frames it took, and each unit's tally.</summary>
	[Serializable]
	public sealed class FightSummary
	{
		public string state;

		public int rounds;

		public int beats;

		public int frames;

		public List<FightTally> units = new List<FightTally>();

		/// <summary>A unit's tally, or null.</summary>
		public FightTally Of(int unit)
		{
			return units.FirstOrDefault(t => t.unit == unit);
		}

		/// <summary>The summary over these beats, ended as state after rounds.</summary>
		public static FightSummary Of(IReadOnlyList<FightBeat> beats, string state, int rounds)
		{
			FightSummary summary = new FightSummary { state = state, rounds = rounds, beats = beats.Count, frames = beats.Sum(b => b.frames) };
			Dictionary<int, FightTally> tallies = new Dictionary<int, FightTally>();
			FightTally Tally(int index, IReadOnlyList<FightUnitState> units)
			{
				if (!tallies.TryGetValue(index, out FightTally tally))
				{
					FightUnitState unit = units.FirstOrDefault(u => u.index == index);
					tally = new FightTally { unit = index, label = unit?.label, ally = unit != null && unit.ally };
					tallies[index] = tally;
				}
				return tally;
			}
			foreach (FightBeat beat in beats)
			{
				foreach (FightUnitState unit in beat.units)
				{
					FightTally tally = Tally(unit.index, beat.units);
					tally.down = unit.dead || unit.gone;
				}
				if (beat.kind == FightBeatKinds.Turn && beat.actor >= 0)
				{
					Tally(beat.actor, beat.units).turns++;
				}
				foreach (FightEvent e in beat.events)
				{
					if (e.unit < 0)
					{
						continue;
					}
					switch (e.kind)
					{
						case FightEventKinds.Damage:
							Tally(e.unit, beat.units).taken += e.healthLost + e.armorBroken;
							if (e.other >= 0 && e.other != e.unit)
							{
								Tally(e.other, beat.units).dealt += e.healthLost + e.armorBroken;
							}
							break;
						case FightEventKinds.Healed:
							Tally(e.unit, beat.units).healed += e.amount;
							break;
						case FightEventKinds.Died:
							if (e.other >= 0 && e.other != e.unit)
							{
								Tally(e.other, beat.units).defeated++;
							}
							break;
						case FightEventKinds.Used:
							Tally(e.unit, beat.units).abilities++;
							break;
					}
				}
			}
			summary.units = tallies.Values.OrderBy(t => t.unit).ToList();
			return summary;
		}

		/// <summary>The summary as JSON, for comparing two runs.</summary>
		public string Signature()
		{
			return JsonUtility.ToJson(this);
		}
	}

	/// <summary>Why the player's order can't be carried out, as codes.</summary>
	public static class FightRefusals
	{
		/// <summary>The fight isn't waiting for the player.</summary>
		public const string NotYourTurn = "not_your_turn";

		/// <summary>The unit has no ability of that id.</summary>
		public const string UnknownAbility = "unknown_ability";

		/// <summary>It can't be used now (on cooldown, too few actions, or its own condition).</summary>
		public const string CannotUse = "cannot_use";

		/// <summary>The target is out of its reach.</summary>
		public const string OutOfReach = "out_of_reach";

		/// <summary>It can't be used on that unit (the wrong side, one it can't target) or on a hex (it takes a unit), or the other way round.</summary>
		public const string WrongTarget = "wrong_target";

		/// <summary>A melee ability on a unit the user can't walk next to this turn.</summary>
		public const string CantReach = "cant_reach";

		/// <summary>A melee ability on a unit every hex next to which is taken or blocked, so nobody can walk up to it.</summary>
		public const string HemmedIn = "hemmed_in";

		/// <summary>A walk to a hex the unit can't reach this turn (or can't walk at all).</summary>
		public const string CantWalk = "cant_walk";

		/// <summary>The order was given, but the unit did nothing with it.</summary>
		public const string NothingHappened = "nothing_happened";

		/// <summary>The unit aimed at is defeated.</summary>
		public const string Defeated = "defeated";

		/// <summary>An ability used on enemies aimed at a unit of the user's side.</summary>
		public const string OnYourSide = "on_your_side";

		/// <summary>An ability used on enemies aimed at its user itself.</summary>
		public const string ItsUser = "its_user";

		/// <summary>An ability used on the user's side aimed at an enemy.</summary>
		public const string AnEnemy = "an_enemy";

		/// <summary>The unit aimed at can't be aimed at now (the game's NON_TARGETABLE).</summary>
		public const string NotTargetable = "not_targetable";

		/// <summary>The unit aimed at is left out by the ability's own condition (its custom target filter).</summary>
		public const string LeftOut = "left_out";

		/// <summary>A hex in reach an ability needing an empty hex was aimed at has a unit on it (or is its user's own).</summary>
		public const string Taken = "taken";

		/// <summary>A hex in reach holds a rock the ability can't be aimed at.</summary>
		public const string OnRock = "on_rock";

		/// <summary>A rock stands on the line to a hex in reach, and the ability needs a clear line.</summary>
		public const string RockInLine = "rock_in_line";
	}

	/// <summary>One ability of the player's unit as its turn stands: its id, whether it is its default attack, whether it can be used now (and why not: on cooldown for some turns, too few actions), its cost, how it is aimed (melee, at a unit or a hex, on itself, helping), the side it is used on (team: the game's TeamFilter, 0 any, 1 the user's, 2 enemies), its cast range in hexes (reach), its icon's name, whether it can miss (the game's HAS_CHANCE_TO_HIT), and the game's tooltip for it as its fight's skill bar shows it (LocalizationHelper.SkillTooltipInfo: tipName, tipText with its values filled for its user, tipCooldown the game's cooldown line; null when the game's text can't be read).</summary>
	[Serializable]
	public sealed class PlayerAbility
	{
		public string id;

		public bool basic;

		public bool usable;

		public int cooldown;

		public bool tooFewActions;

		public int cost;

		public bool melee;

		public bool atUnit;

		public bool self;

		public bool helps;

		public bool area;

		public int team;

		public int reach;

		public string icon;

		public bool canMiss;

		public string tipName;

		public string tipText;

		public string tipCooldown;
	}

	/// <summary>The player's turn as the fight waits for an order: the unit (an index), its actions left (and the most it has a turn, actionsMost), its walk left in hexes (walkLeft, the game's walkSpeedAvailable; walkMost its walkSpeed), the hexes it can walk to, its abilities in the order the game's skill bar shows them (the default attack first), and the unit its last order walked it up to without using the ability yet (walkedUpTo, an index, -1: none; walkedUpWith, that ability), which the game's confirm leaves to a second click.</summary>
	[Serializable]
	public sealed class PlayerTurn
	{
		public int unit;

		public float actions;

		public float actionsMost;

		public int walkLeft;

		public int walkMost;

		public List<BoardHex> walk = new List<BoardHex>();

		public List<PlayerAbility> abilities = new List<PlayerAbility>();

		public int walkedUpTo = -1;

		public string walkedUpWith;

		/// <summary>An ability by id, or null.</summary>
		public PlayerAbility Ability(string id)
		{
			return abilities.FirstOrDefault(a => a.id == id);
		}
	}

	/// <summary>Where an ability of the player's unit can be used from where it stands: the hexes it reaches (for a melee one, those next to it and those it can walk to), the units it can be used on now (indices), and, aimed at a unit or hex, its area there (and whether it walks up to that unit first).</summary>
	[Serializable]
	public sealed class PlayerReach
	{
		public string ability;

		public List<BoardHex> range = new List<BoardHex>();

		public List<int> targets = new List<int>();

		public List<BoardHex> area = new List<BoardHex>();

		public bool aimed;

		public BoardHex aim;

		/// <summary>Why it can't be used on what it was aimed at (FightRefusals), or null.</summary>
		public string refusal;

		/// <summary>Aimed at a unit it can be used on that stands farther than next to its user (a melee ability): the order walks the user up to it, and a second order uses it, as the game's confirm does.</summary>
		public bool walksFirst;
	}
}
