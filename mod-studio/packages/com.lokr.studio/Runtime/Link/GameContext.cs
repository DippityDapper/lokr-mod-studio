using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The kinds of layer the game reports open (a context's layers' kind).</summary>
	public static class GameLayerKinds
	{
		/// <summary>One of the game's windows (title, atlas, map screens).</summary>
		public const string Window = "window";

		/// <summary>The settings.</summary>
		public const string Options = "options";

		/// <summary>A message waiting for an answer.</summary>
		public const string Modal = "modal";

		/// <summary>A story dialog.</summary>
		public const string Dialog = "dialog";

		/// <summary>A comic.</summary>
		public const string Comic = "comic";

		/// <summary>A cutscene.</summary>
		public const string Cinematic = "cinematic";

		/// <summary>The mods menu.</summary>
		public const string ModsMenu = "modsMenu";

		/// <summary>The bug report.</summary>
		public const string BugReport = "bugReport";

		/// <summary>A developer overlay.</summary>
		public const string Developer = "developer";

		/// <summary>A scene loading.</summary>
		public const string Loading = "loading";

		/// <summary>The game's end panel over a test fight that is over (Restart, Exit).</summary>
		public const string TestFightEnd = "testFightEnd";
	}

	/// <summary>The sides and controllers a fight's unit has (a context unit's side and control, a spawn's side and control).</summary>
	public static class FightSides
	{
		/// <summary>The player's side, or played by the player.</summary>
		public const string Player = "player";

		/// <summary>The enemy's side.</summary>
		public const string Enemy = "enemy";

		/// <summary>Neither side; as a control, a neutral side's unit neither the AI nor the player plays (villagers), until one is given it.</summary>
		public const string Neutral = "neutral";

		/// <summary>Controlled by the game's AI.</summary>
		public const string Ai = "ai";

		/// <summary>Controlled by no one (does nothing on its turns).</summary>
		public const string Passive = "passive";
	}

	/// <summary>Something the game names by id, with the name it sent when it sent one (a text key of the game's or the words themselves), or null.</summary>
	public sealed class GameThing
	{
		/// <summary>Its id as the game gave it.</summary>
		public string Id { get; private set; }

		/// <summary>The name the game sent with it (a text key or words), or null.</summary>
		public string Name { get; private set; }

		/// <summary>A thing the game sent as its id (a string or number) or as an object with "id" (or the first of these other fields it has) and "name"; null when it sent nothing.</summary>
		public static GameThing From(JSONNode value, params string[] idFields)
		{
			if (value == null || value.IsNull)
			{
				return null;
			}
			if (value.IsObject)
			{
				string id = GameState.Text(value["id"]);
				foreach (string field in idFields)
				{
					id = id ?? GameState.Text(value[field]);
				}
				return id == null ? null : new GameThing { Id = id, Name = GameState.Text(value["name"]) };
			}
			string text = GameState.Text(value);
			return text == null ? null : new GameThing { Id = text };
		}

		/// <summary>The things of a JSON array (ids or objects), those without an id passed over.</summary>
		public static IReadOnlyList<GameThing> ListFrom(JSONNode list, params string[] idFields)
		{
			List<GameThing> things = new List<GameThing>();
			if (list != null && list.IsArray)
			{
				foreach (JSONNode item in list.Children)
				{
					GameThing thing = From(item, idFields);
					if (thing != null)
					{
						things.Add(thing);
					}
				}
			}
			return things;
		}
	}

	/// <summary>One of a book's replies as the game shows it (a dialog layer's replies, an answer's): its index (the answer request's choice), its words in the game's language, and whether it can be picked now (not when it needs something the party hasn't).</summary>
	public sealed class GameDialogReply
	{
		/// <summary>Its index, as the answer request's choice takes it.</summary>
		public int Index { get; private set; }

		/// <summary>Its words in the game's language, or null when not told.</summary>
		public string Text { get; private set; }

		/// <summary>Whether it can be picked now.</summary>
		public bool Available { get; private set; } = true;

		/// <summary>The replies a dialog layer or an answer lists (none when it lists none: an older game), each as the game sent it (its index its place in the list when not told).</summary>
		public static IReadOnlyList<GameDialogReply> ListFrom(JSONNode replies)
		{
			List<GameDialogReply> list = new List<GameDialogReply>();
			if (replies == null || !replies.IsArray)
			{
				return list;
			}
			int place = 0;
			foreach (JSONNode reply in replies.Children)
			{
				if (reply != null && reply.IsObject)
				{
					list.Add(new GameDialogReply
					{
						Index = reply.HasKey("index") ? reply["index"].AsInt : place,
						Text = GameState.Text(reply["text"]),
						Available = !reply.HasKey("available") || reply["available"].AsBool
					});
				}
				place++;
			}
			return list;
		}
	}

	/// <summary>One layer open in the game (a context's layers' entry, bottom to top): its kind (GameLayerKinds), the game's class and id for it, and what its kind tells.</summary>
	public sealed class GameLayer
	{
		/// <summary>Its kind (GameLayerKinds).</summary>
		public string Kind { get; private set; }

		/// <summary>The game's class for it (an engine name: for logs and matching, never shown).</summary>
		public string Class { get; private set; }

		/// <summary>The game's id for it, when it has one.</summary>
		public string Id { get; private set; }

		/// <summary>Options: where they were opened from (title, atlas, map, fight).</summary>
		public string Context { get; private set; }

		/// <summary>Options: the sub-panel open (language, video, controller), or null.</summary>
		public string Panel { get; private set; }

		/// <summary>Dialog: the dialog's id.</summary>
		public string Dialog { get; private set; }

		/// <summary>Dialog: the node it is on.</summary>
		public string Node { get; private set; }

		/// <summary>Dialog: how many answers it offers.</summary>
		public int Answers { get; private set; }

		/// <summary>Dialog: its replies with their words and whether each can be picked now (empty when the game doesn't tell them: an older game).</summary>
		public IReadOnlyList<GameDialogReply> Replies { get; private set; } = new GameDialogReply[0];

		/// <summary>Comic: its name.</summary>
		public string Name { get; private set; }

		/// <summary>Cinematic: whether it can be skipped.</summary>
		public bool Skippable { get; private set; }

		/// <summary>Whether the game waits for the player's click on it (the atlas's unlock reveal shown, a comic, a book, a fight's continue arrow).</summary>
		public bool WaitsForClick { get; private set; }

		/// <summary>Dialog: whether a continue shows; cinematic: whether its continue arrow shows.</summary>
		public bool Continue { get; private set; }

		/// <summary>The atlas's unlock reveal (shown, or coming: the atlas opened on unlocks not seen yet).</summary>
		public bool Unlocks { get; private set; }

		/// <summary>The unlock reveal: how many adventures and heroes it shows (0 until it shows).</summary>
		public int Revealed { get; private set; }

		/// <summary>The unlock reveal: the adventures it shows (none until it shows).</summary>
		public IReadOnlyList<string> Adventures { get; private set; } = new string[0];

		/// <summary>A test fight's end panel: the fight's result (victory, defeat, leftToMap).</summary>
		public string Result { get; private set; }

		/// <summary>A test fight's end panel: where its Exit goes (atlas or title).</summary>
		public string ExitTo { get; private set; }

		/// <summary>A test fight's end panel: the party's units that fell (their defs).</summary>
		public IReadOnlyList<string> Fell { get; private set; } = new string[0];

		/// <summary>A layer as the game sent it.</summary>
		public static GameLayer From(JSONNode layer)
		{
			return new GameLayer
			{
				Kind = GameState.Text(layer["kind"]),
				Class = GameState.Text(layer["class"]),
				Id = GameState.Text(layer["id"]),
				Context = GameState.Text(layer["context"]),
				Panel = GameState.Text(layer["panel"]),
				Dialog = GameState.Text(layer["dialog"]),
				Node = GameState.Text(layer["node"]),
				Answers = layer["answers"].AsInt,
				Replies = GameDialogReply.ListFrom(layer["replies"]),
				Name = GameState.Text(layer["name"]),
				Skippable = layer["skippable"].AsBool,
				WaitsForClick = layer["waitsForClick"].AsBool,
				Continue = layer["continue"].AsBool,
				Unlocks = layer["unlocks"].AsBool,
				Adventures = GameState.Strings(layer["adventures"]),
				Result = GameState.Text(layer["result"]),
				ExitTo = GameState.Text(layer["exitTo"]),
				Fell = GameState.Strings(layer["fell"]),
				Revealed = (layer["adventures"].IsArray ? layer["adventures"].Count : 0) + (layer["heroes"].IsArray ? layer["heroes"].Count : 0)
			};
		}
	}

	/// <summary>What is chosen on the atlas: the roster open or not, the hero it shows (the party slot it is in, whether a slot is being chosen for it), the party, the adventure brief open, the arena or achievements open.</summary>
	public sealed class AtlasSelection
	{
		/// <summary>Whether the roster is open.</summary>
		public bool Roster { get; private set; }

		/// <summary>The hero the roster shows, or null when its detail isn't shown.</summary>
		public GameThing RosterHero { get; private set; }

		/// <summary>The party slot the hero shown is in (legend, left, right), or null.</summary>
		public string SlotFor { get; private set; }

		/// <summary>Whether a party slot is being chosen for the hero shown.</summary>
		public bool ChoosingSlot { get; private set; }

		/// <summary>Whether the arena is open.</summary>
		public bool Arena { get; private set; }

		/// <summary>Whether the achievements are open.</summary>
		public bool Achievements { get; private set; }

		/// <summary>The party's heroes.</summary>
		public IReadOnlyList<GameThing> Party { get; private set; } = new GameThing[0];

		/// <summary>The adventure whose brief is open, or null.</summary>
		public GameThing BriefAdventure { get; private set; }

		/// <summary>The brief's difficulty, or null.</summary>
		public string BriefDifficulty { get; private set; }

		/// <summary>The atlas whose page is shown (protocol 5), or null.</summary>
		public string Page { get; private set; }

		/// <summary>Every page's atlas, in the arrows' order (protocol 5; none from an older game).</summary>
		public IReadOnlyList<string> Pages { get; private set; } = new string[0];

		/// <summary>The atlas's selection as a context's select tells it.</summary>
		public static AtlasSelection From(JSONNode select)
		{
			JSONNode brief = select["brief"];
			return new AtlasSelection
			{
				Page = GameState.Text(select["page"]),
				Pages = GameState.Strings(select["pages"]),
				Roster = select["roster"].AsBool || select.HasKey("rosterHero"),
				RosterHero = GameThing.From(select["rosterHero"], "hero"),
				SlotFor = GameState.Text(select["slotFor"]),
				ChoosingSlot = select["choosingSlot"].AsBool,
				Arena = select["arena"].AsBool,
				Achievements = select["achievements"].AsBool,
				Party = GameThing.ListFrom(select["party"], "hero"),
				BriefAdventure = brief.IsObject ? GameThing.From(brief["adventure"]) : null,
				BriefDifficulty = brief.IsObject ? GameState.Text(brief["difficulty"]) : null
			};
		}
	}

	/// <summary>What is chosen on an adventure's map: the node the run is on, its ways on, the node clicked first, the hero whose details are open (and their skill picker), and the item being used.</summary>
	public sealed class MapSelection
	{
		/// <summary>The node the run is on, or null.</summary>
		public string Node { get; private set; }

		/// <summary>Whether the map waits for the player to choose a way.</summary>
		public bool Waiting { get; private set; }

		/// <summary>The nodes its ways lead to.</summary>
		public IReadOnlyList<string> Ways { get; private set; } = new string[0];

		/// <summary>The node clicked first (waiting for the second click), or null.</summary>
		public string Clicked { get; private set; }

		/// <summary>The hero whose details are open, or null.</summary>
		public GameThing HeroDetails { get; private set; }

		/// <summary>Whether that hero's skill picker is open.</summary>
		public bool SkillPicker { get; private set; }

		/// <summary>The item being used, or null.</summary>
		public GameThing UsingItem { get; private set; }

		/// <summary>The hero the item is being used on, or null.</summary>
		public GameThing UsingOn { get; private set; }

		/// <summary>The map's selection as a context's select tells it.</summary>
		public static MapSelection From(JSONNode select)
		{
			JSONNode item = select["usingItem"];
			return new MapSelection
			{
				Node = GameState.Text(select["node"]),
				Waiting = select["waiting"].AsBool,
				Ways = GameState.Strings(select["ways"]),
				Clicked = GameState.Text(select["clicked"]),
				HeroDetails = GameThing.From(select["heroDetails"], "hero"),
				SkillPicker = select["skillPicker"].AsBool,
				UsingItem = item.IsObject ? GameThing.From(item["item"]) : null,
				UsingOn = item.IsObject ? GameThing.From(item["on"], "hero") : null
			};
		}
	}

	/// <summary>What is chosen in a fight: whose turn it is, the ability being aimed (at a unit or a hex, the units it would hit and the chance to hit), the unit whose details are open, and whether the game takes the player's input.</summary>
	public sealed class FightSelection
	{
		/// <summary>The runtime id of the unit whose turn it is, or null.</summary>
		public string TurnUnit { get; private set; }

		/// <summary>The unit id (its definition) of the unit whose turn it is, or null.</summary>
		public string TurnDef { get; private set; }

		/// <summary>The ability being aimed, or null.</summary>
		public string AimAbility { get; private set; }

		/// <summary>The runtime id of the unit aimed at, or null.</summary>
		public string AimUnit { get; private set; }

		/// <summary>Whether a hex is aimed at (AimHex then says which).</summary>
		public bool AimsAtHex { get; private set; }

		/// <summary>The hex aimed at.</summary>
		public (int x, int y) AimHex { get; private set; }

		/// <summary>The runtime ids of the units the aim would hit.</summary>
		public IReadOnlyList<string> WouldHit { get; private set; } = new string[0];

		/// <summary>The chance to hit, 0 to 1, or a negative number when not told.</summary>
		public float Chance { get; private set; } = -1f;

		/// <summary>The runtime id of the unit whose details are open, or null.</summary>
		public string Details { get; private set; }

		/// <summary>Whether the game takes the player's input now.</summary>
		public bool Input { get; private set; }

		/// <summary>Whether the game said whether it takes the player's input (else Input is only a guess).</summary>
		public bool InputTold { get; private set; }

		/// <summary>The fight's selection as a context's select tells it.</summary>
		public static FightSelection From(JSONNode select)
		{
			JSONNode turn = select["turn"];
			JSONNode aiming = select["aiming"];
			FightSelection read = new FightSelection
			{
				TurnUnit = turn.IsObject ? GameState.Text(turn["unit"]) : GameState.Text(turn),
				TurnDef = turn.IsObject ? GameState.Text(turn["def"]) : null,
				Details = GameState.Text(select["details"]),
				Input = select["input"].AsBool,
				InputTold = select.HasKey("input")
			};
			if (aiming.IsObject)
			{
				read.AimAbility = GameState.Text(aiming["ability"]);
				read.AimUnit = GameState.Text(aiming["unit"]);
				JSONNode hex = aiming["hex"];
				if (hex.IsArray && hex.Count >= 2)
				{
					read.AimsAtHex = true;
					read.AimHex = (hex[0].AsInt, hex[1].AsInt);
				}
				read.WouldHit = GameState.Strings(aiming["wouldHit"]);
				if (aiming.HasKey("chance") && !aiming["chance"].IsNull)
				{
					float chance = aiming["chance"].AsFloat;
					read.Chance = chance > 1f ? chance / 100f : chance;
				}
			}
			return read;
		}
	}

	/// <summary>What is chosen at the title: the save slot in use and whether the mods menu is open.</summary>
	public sealed class TitleSelection
	{
		/// <summary>The save slot in use (counted from 1), or 0 when not told.</summary>
		public int Slot { get; private set; }

		/// <summary>Whether the mods menu is open.</summary>
		public bool ModsMenu { get; private set; }

		/// <summary>The title's selection as a context's select tells it.</summary>
		public static TitleSelection From(JSONNode select)
		{
			return new TitleSelection { Slot = select["slot"].AsInt, ModsMenu = select["modsMenu"].AsBool };
		}
	}

	/// <summary>A status on a fight's unit: its id and the turns it has left (0 when it lasts or isn't told).</summary>
	public sealed class FightStatus
	{
		/// <summary>The status's id (a modifier of the game's).</summary>
		public string Id { get; private set; }

		/// <summary>The turns it has left (0: not told, or lasting).</summary>
		public int Turns { get; private set; }

		/// <summary>A status as the game sent it (an object with status, or protocol 1's id, and turns; or its id alone).</summary>
		public static FightStatus From(JSONNode status)
		{
			string id = status.IsObject ? GameState.Text(status["status"]) ?? GameState.Text(status["id"]) : GameState.Text(status);
			return id == null ? null : new FightStatus { Id = id, Turns = status.IsObject ? status["turns"].AsInt : 0 };
		}
	}

	/// <summary>A skill a fight's unit has, as the game reports it: its ability id, whether it is used from the skill bar (active), whether it is the default attack, and its cooldown in turns (0 when ready).</summary>
	public sealed class FightSkill
	{
		/// <summary>Its ability id.</summary>
		public string Ability { get; private set; }

		/// <summary>Whether it is used from the skill bar (the default attack and abilities; false for traits and other passives).</summary>
		public bool Active { get; private set; }

		/// <summary>Whether it is the unit's default attack.</summary>
		public bool Default { get; private set; }

		/// <summary>Turns left before it can be used again (0 when ready).</summary>
		public int Cooldown { get; private set; }

		/// <summary>A skill as a unit's skills list it, or null without an ability id.</summary>
		public static FightSkill From(JSONNode skill)
		{
			string ability = skill.IsObject ? GameState.Text(skill["ability"]) : GameState.Text(skill);
			return string.IsNullOrEmpty(ability) ? null : new FightSkill { Ability = ability, Active = skill.IsObject && skill["active"].AsBool, Default = skill.IsObject && skill["default"].AsBool, Cooldown = skill.IsObject ? skill["cooldown"].AsInt : 0 };
		}
	}

	/// <summary>A unit in the fight as the game reports it: its runtime id and unit id, its name (a text key or words), side and controller, health, armor and action points with their maxima, cooldowns, skills and statuses.</summary>
	public sealed class FightUnit
	{
		/// <summary>Its runtime id in the fight (what unit requests name).</summary>
		public string Unit { get; private set; }

		/// <summary>Its unit id (definition).</summary>
		public string Def { get; private set; }

		/// <summary>Its level in its chain of levels, as the game told (protocol 3), or 0 when not told.</summary>
		public int Level { get; private set; }

		/// <summary>How many levels its chain has, as the game told (protocol 3), or 0 when not told.</summary>
		public int Levels { get; private set; }

		/// <summary>Its name as the game sent it (a text key or words), or null.</summary>
		public string Name { get; private set; }

		/// <summary>Its side (FightSides: player, enemy, neutral).</summary>
		public string Side { get; private set; }

		/// <summary>Who controls it (FightSides: player, ai, passive).</summary>
		public string Control { get; private set; }

		/// <summary>Its health left.</summary>
		public int Health { get; private set; }

		/// <summary>Its most health.</summary>
		public int HealthMax { get; private set; }

		/// <summary>Its armor left.</summary>
		public int Armor { get; private set; }

		/// <summary>Its most armor.</summary>
		public int ArmorMax { get; private set; }

		/// <summary>Its action points left.</summary>
		public int Ap { get; private set; }

		/// <summary>Its most action points.</summary>
		public int ApMax { get; private set; }

		/// <summary>Its abilities' cooldowns, in turns, by ability id.</summary>
		public IReadOnlyDictionary<string, int> Cooldowns { get; private set; } = new Dictionary<string, int>();

		/// <summary>Its statuses.</summary>
		public IReadOnlyList<FightStatus> Statuses { get; private set; } = new FightStatus[0];

		/// <summary>Every skill it has now, in its kit's order (the game's skills; empty when the game didn't tell: SkillsTold).</summary>
		public IReadOnlyList<FightSkill> Skills { get; private set; } = new FightSkill[0];

		/// <summary>Whether the game told its skills (a game from 2026-12-25 on), so Skills is all it has.</summary>
		public bool SkillsTold { get; private set; }

		/// <summary>Whether it is defeated (no health left).</summary>
		public bool Defeated => Health <= 0;

		/// <summary>Whether the game says it is dead.</summary>
		public bool Dead { get; private set; }

		/// <summary>Its hex, [q, r] of the room, or null when not told.</summary>
		public int[] Hex { get; private set; }

		/// <summary>Whether the game told its health (else Health is 0 for not known).</summary>
		public bool HealthTold { get; private set; }

		/// <summary>Whether it is on the player's side.</summary>
		public bool Ally => Side == FightSides.Player;

		/// <summary>A unit as a context's fight lists it.</summary>
		public static FightUnit From(JSONNode unit)
		{
			Dictionary<string, int> cooldowns = new Dictionary<string, int>(StringComparer.Ordinal);
			if (unit["cooldowns"].IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> entry in unit["cooldowns"].Linq)
				{
					cooldowns[entry.Key] = entry.Value.AsInt;
				}
			}
			List<FightStatus> statuses = new List<FightStatus>();
			if (unit["statuses"].IsArray)
			{
				foreach (JSONNode status in unit["statuses"].Children)
				{
					FightStatus read = FightStatus.From(status);
					if (read != null)
					{
						statuses.Add(read);
					}
				}
			}
			List<FightSkill> skills = new List<FightSkill>();
			if (unit["skills"].IsArray)
			{
				foreach (JSONNode skill in unit["skills"].Children)
				{
					FightSkill read = FightSkill.From(skill);
					if (read != null)
					{
						skills.Add(read);
					}
				}
			}
			return new FightUnit
			{
				Skills = skills,
				SkillsTold = unit["skills"].IsArray,
				Unit = GameState.Text(unit["unit"]),
				Def = GameState.Text(unit["def"]),
				Level = unit["level"].AsInt,
				Levels = unit["levels"].AsInt,
				Name = GameState.Text(unit["name"]),
				Side = GameState.Text(unit["side"]),
				Control = GameState.Text(unit["control"]),
				Health = unit["health"].AsInt,
				HealthMax = unit["healthMax"].AsInt,
				Armor = unit["armor"].AsInt,
				ArmorMax = unit["armorMax"].AsInt,
				Ap = unit["ap"].AsInt,
				ApMax = unit["apMax"].AsInt,
				Cooldowns = cooldowns,
				Statuses = statuses,
				Dead = unit["dead"].AsBool,
				HealthTold = unit.HasKey("health"),
				Hex = unit["hex"].IsArray && unit["hex"].Count >= 2 ? new[] { unit["hex"][0].AsInt, unit["hex"][1].AsInt } : null
			};
		}
	}

	/// <summary>The fight going on as the game reports it: its encounter, room n of m, round, turn order, seed, result, units, and the program's controls on it (AI playing the player's side, unlimited actions, paused, speed).</summary>
	public sealed class FightContext
	{
		/// <summary>Its encounter, or null.</summary>
		public string Encounter { get; private set; }

		/// <summary>The room being fought, counted from 1 (0 when not told).</summary>
		public int Room { get; private set; }

		/// <summary>How many rooms the encounter has (0 when not told).</summary>
		public int Rooms { get; private set; }

		/// <summary>Its round (0 before the first or when not counted).</summary>
		public int Round { get; private set; }

		/// <summary>Whether the fight proper has begun (after its opening cinematic), or null when the game didn't say.</summary>
		public bool? Fighting { get; private set; }

		/// <summary>The runtime ids of the units in turn order.</summary>
		public IReadOnlyList<string> Order { get; private set; } = new string[0];

		/// <summary>Whether it is a test fight started by the program.</summary>
		public bool TestFight { get; private set; }

		/// <summary>Its seed as the game wrote it, or null.</summary>
		public string Seed { get; private set; }

		/// <summary>Its result so far (none, victory, defeat, leftToMap), or null.</summary>
		public string Result { get; private set; }

		/// <summary>Its units, in the game's order.</summary>
		public IReadOnlyList<FightUnit> Units { get; private set; } = new FightUnit[0];

		/// <summary>Whether the game's AI plays the player's side.</summary>
		public bool AiPlaysPlayer { get; private set; }

		/// <summary>Whether actions are unlimited (action points and cooldowns refilled).</summary>
		public bool Unlimited { get; private set; }

		/// <summary>Whether it is paused.</summary>
		public bool Paused { get; private set; }

		/// <summary>The game's speed (1 when not told).</summary>
		public float Speed { get; private set; } = 1f;

		/// <summary>Whether it has a result (won, lost or left).</summary>
		public bool Over => Result != null && Result != "none";

		/// <summary>A unit by runtime id, or null.</summary>
		public FightUnit Unit(string unit)
		{
			return unit == null ? null : Units.FirstOrDefault(u => u.Unit == unit);
		}

		/// <summary>The fight as a context's fight tells it.</summary>
		public static FightContext From(JSONNode fight)
		{
			List<FightUnit> units = new List<FightUnit>();
			if (fight["units"].IsArray)
			{
				foreach (JSONNode unit in fight["units"].Children)
				{
					if (unit.IsObject)
					{
						units.Add(FightUnit.From(unit));
					}
				}
			}
			float speed = fight.HasKey("speed") && !fight["speed"].IsNull ? fight["speed"].AsFloat : 1f;
			return new FightContext
			{
				Encounter = GameState.Text(fight["encounter"]),
				Room = fight["room"].AsInt,
				Rooms = fight["rooms"].AsInt,
				Round = fight["round"].AsInt,
				Fighting = fight.HasKey("fighting") ? fight["fighting"].AsBool : (bool?)null,
				Order = GameState.Strings(fight["order"]),
				TestFight = fight["testFight"].AsBool,
				Seed = GameState.Text(fight["seed"]),
				Result = GameState.Text(fight["result"]),
				Units = units,
				AiPlaysPlayer = fight["aiPlaysPlayer"].AsBool,
				Unlimited = fight["unlimited"].AsBool,
				Paused = fight["paused"].AsBool,
				Speed = speed > 0f ? speed : 1f
			};
		}

		/// <summary>A fight as an old game's state tells it (its encounter, room, rooms, round, result and whether it is a test fight).</summary>
		internal static FightContext FromState(GameState state)
		{
			return new FightContext
			{
				Encounter = state.Encounter,
				Room = state.Room,
				Rooms = state.Rooms,
				Round = state.Round,
				Fighting = state.Fighting,
				Result = state.Result,
				TestFight = state.TestFight
			};
		}
	}

	/// <summary>A hero of the run's party: who (and its unit), level, experience and the skill picks made.</summary>
	public sealed class RunHero
	{
		/// <summary>The hero (its hero id, the unit's unique id).</summary>
		public GameThing Hero { get; private set; }

		/// <summary>The unit id it plays as, or null when not told.</summary>
		public string Unit { get; private set; }

		/// <summary>Its level (0 when not told).</summary>
		public int Level { get; private set; }

		/// <summary>Its experience (0 when not told).</summary>
		public int Xp { get; private set; }

		/// <summary>The ability ids picked at its levels, in order.</summary>
		public IReadOnlyList<string> Picks { get; private set; } = new string[0];

		/// <summary>A party hero as the run lists it.</summary>
		public static RunHero From(JSONNode hero)
		{
			if (hero == null || !hero.IsObject)
			{
				return new RunHero { Hero = GameThing.From(hero) };
			}
			List<string> picks = new List<string>();
			if (hero["abilities"].IsArray)
			{
				picks.AddRange(GameState.Strings(hero["abilities"]));
			}
			else if (hero["picks"].IsArray)
			{
				picks.AddRange(GameState.Strings(hero["picks"]));
			}
			else if (hero["picks"].IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> level in hero["picks"].Linq.OrderBy(p => p.Key, StringComparer.Ordinal))
				{
					picks.AddRange(level.Value.IsArray ? GameState.Strings(level.Value) : new[] { level.Value.Value });
				}
			}
			return new RunHero { Hero = GameThing.From(hero["hero"], "id"), Unit = GameState.Text(hero["def"]) ?? GameState.Text(hero["unit"]), Level = hero["level"].AsInt, Xp = hero["xp"].AsInt, Picks = picks };
		}
	}

	/// <summary>The run going on (an adventure on its map): the adventure, its seed and how far its choice log got, the node and its ways, the guild's loot, difficulty, party and items.</summary>
	public sealed class RunContext
	{
		/// <summary>Its adventure, or null.</summary>
		public GameThing Adventure { get; private set; }

		/// <summary>Its seed as the game wrote it, or null.</summary>
		public string Seed { get; private set; }

		/// <summary>How many choices its log holds.</summary>
		public int Choices { get; private set; }

		/// <summary>The node it is on, or null.</summary>
		public string Node { get; private set; }

		/// <summary>The nodes its ways lead to.</summary>
		public IReadOnlyList<string> Ways { get; private set; } = new string[0];

		/// <summary>The guild's gold.</summary>
		public int Gold { get; private set; }

		/// <summary>The guild's gems.</summary>
		public int Gems { get; private set; }

		/// <summary>The guild's food.</summary>
		public int Food { get; private set; }

		/// <summary>The guild's fame.</summary>
		public int Fame { get; private set; }

		/// <summary>The stars earned.</summary>
		public int Stars { get; private set; }

		/// <summary>The experience earned.</summary>
		public int Xp { get; private set; }

		/// <summary>Its difficulty, or null.</summary>
		public string Difficulty { get; private set; }

		/// <summary>Its party.</summary>
		public IReadOnlyList<RunHero> Party { get; private set; } = new RunHero[0];

		/// <summary>The ids of the items it holds.</summary>
		public IReadOnlyList<string> Items { get; private set; } = new string[0];

		/// <summary>The run as a context's run tells it.</summary>
		public static RunContext From(JSONNode run)
		{
			List<RunHero> party = new List<RunHero>();
			if (run["party"].IsArray)
			{
				foreach (JSONNode hero in run["party"].Children)
				{
					RunHero read = RunHero.From(hero);
					if (read.Hero != null)
					{
						party.Add(read);
					}
				}
			}
			return new RunContext
			{
				Adventure = GameThing.From(run["adventure"]),
				Seed = GameState.Text(run["seed"]),
				Choices = run["choices"].IsArray ? run["choices"].Count : run["choices"].AsInt,
				Node = GameState.Text(run["node"]),
				Ways = GameState.Strings(run["ways"]),
				Gold = run["gold"].AsInt,
				Gems = run["gems"].AsInt,
				Food = run["food"].AsInt,
				Fame = run["fame"].AsInt,
				Stars = run["stars"].AsInt,
				Xp = run["xp"].AsInt,
				Difficulty = GameState.Text(run["difficulty"]),
				Party = party,
				Items = ItemsOf(run["items"])
			};
		}

		/// <summary>The items a run carries, one entry each: protocol 2's {item, count} objects, or protocol 1's ids.</summary>
		private static IReadOnlyList<string> ItemsOf(JSONNode items)
		{
			List<string> list = new List<string>();
			if (items == null || !items.IsArray)
			{
				return list;
			}
			foreach (JSONNode item in items.Children)
			{
				string id = item.IsObject ? GameState.Text(item["item"]) : GameState.Text(item);
				int count = item.IsObject && item.HasKey("count") ? Math.Max(0, item["count"].AsInt) : 1;
				for (int i = 0; id != null && i < count; i++)
				{
					list.Add(id);
				}
			}
			return list;
		}
	}

	/// <summary>The profile the game plays on: the player's own (game), the throwaway test profile or a saved test profile (its name), and its roster.</summary>
	public sealed class ProfileContext
	{
		/// <summary>The player's own profile.</summary>
		public const string GameKind = "game";

		/// <summary>The throwaway test profile, wiped each time.</summary>
		public const string Throwaway = "throwaway";

		/// <summary>A saved test profile the modder returns to.</summary>
		public const string Saved = "saved";

		/// <summary>Which it is (GameKind, Throwaway, Saved).</summary>
		public string Kind { get; private set; }

		/// <summary>A saved test profile's name, or null.</summary>
		public string Name { get; private set; }

		/// <summary>How many heroes its roster has unlocked.</summary>
		public int Unlocked { get; private set; }

		/// <summary>How many heroes its roster lists.</summary>
		public int Roster { get; private set; }

		/// <summary>The profile as a context's profile tells it.</summary>
		public static ProfileContext From(JSONNode profile)
		{
			int unlocked = 0;
			int roster = 0;
			if (profile["roster"].IsArray)
			{
				foreach (JSONNode hero in profile["roster"].Children)
				{
					roster++;
					unlocked += hero.IsObject && hero["unlocked"].AsBool ? 1 : 0;
				}
			}
			return new ProfileContext { Kind = GameState.Text(profile["kind"]), Name = GameState.Text(profile["name"]), Unlocked = unlocked, Roster = roster };
		}
	}

	/// <summary>Where the game is and what is open and chosen there, as its link's context event tells (GAME-LINK protocol: place, scene, layers, top, select, fight, run, profile), or as an old game's state tells (FromState: only what a state event says). Never changed once made.</summary>
	public sealed class GameContext
	{
		/// <summary>No game: every field empty (Place null).</summary>
		public static readonly GameContext None = new GameContext();

		/// <summary>Where the game is (GameState's places), or null while no game is connected.</summary>
		public string Place { get; private set; }

		/// <summary>The game's scene (an engine name: never shown), or null.</summary>
		public string Scene { get; private set; }

		/// <summary>What is open, bottom to top.</summary>
		public IReadOnlyList<GameLayer> Layers { get; private set; } = new GameLayer[0];

		/// <summary>The map's or fight's navigation state name (an engine name), or null.</summary>
		public string Top { get; private set; }

		/// <summary>On the atlas: what is chosen, or null.</summary>
		public AtlasSelection Atlas { get; private set; }

		/// <summary>On the map: what is chosen, or null.</summary>
		public MapSelection Map { get; private set; }

		/// <summary>In a fight: what is chosen, or null.</summary>
		public FightSelection Chosen { get; private set; }

		/// <summary>At the title: what is chosen, or null.</summary>
		public TitleSelection Title { get; private set; }

		/// <summary>The fight going on, or null.</summary>
		public FightContext Fight { get; private set; }

		/// <summary>The run going on, or null.</summary>
		public RunContext Run { get; private set; }

		/// <summary>The profile played on, or null when not told.</summary>
		public ProfileContext Profile { get; private set; }

		/// <summary>Whether it was made from an old game's state (the game sends no context).</summary>
		public bool FromOldState { get; private set; }

		/// <summary>Made from an old game's state: whether its fight proper had begun.</summary>
		public bool StateFighting { get; private set; }

		/// <summary>Made from an old game's state: whether its map waited for the player.</summary>
		public bool StateWaiting { get; private set; }

		/// <summary>The context event's text as it came (to tell a change from the same context sent again), or null.</summary>
		public string Text { get; private set; }

		/// <summary>The topmost layer that isn't a window (an options panel, a modal, a dialog, a comic, a cinematic, the mods menu, the bug report or a developer overlay), or null.</summary>
		public GameLayer Overlay => Layers.LastOrDefault(l => l.Kind != null && l.Kind != GameLayerKinds.Window);

		/// <summary>What waits for the player's click on top (the topmost layer saying so, else the atlas's unlock reveal coming), or null.</summary>
		public GameLayer Waiting => Layers.LastOrDefault(l => l.WaitsForClick) ?? Layers.LastOrDefault(l => l.Unlocks);

		/// <summary>Whether a layer of this kind is open.</summary>
		public bool Has(string kind)
		{
			return Layers.Any(l => l.Kind == kind);
		}

		/// <summary>Whether a window of this class (the game's class name) is open.</summary>
		public bool HasWindow(string className)
		{
			return Layers.Any(l => l.Kind == GameLayerKinds.Window && l.Class == className);
		}

		/// <summary>The context a context event tells (its text kept to compare, taken before reading: reading a missing field of the game's JSON adds it).</summary>
		public static GameContext From(JSONNode context)
		{
			string text = Comparable(context);
			string place = GameState.Text(context["place"]);
			JSONNode select = context["select"];
			List<GameLayer> layers = new List<GameLayer>();
			if (context["layers"].IsArray)
			{
				foreach (JSONNode layer in context["layers"].Children)
				{
					if (layer.IsObject)
					{
						layers.Add(GameLayer.From(layer));
					}
				}
			}
			GameContext read = new GameContext
			{
				Place = place,
				Scene = GameState.Text(context["scene"]),
				Layers = layers,
				Top = GameState.Text(context["top"]),
				Fight = context["fight"].IsObject ? FightContext.From(context["fight"]) : null,
				Run = context["run"].IsObject ? RunContext.From(context["run"]) : null,
				Profile = context["profile"].IsObject ? ProfileContext.From(context["profile"]) : null,
				Text = text
			};
			if (select.IsObject)
			{
				switch (place)
				{
					case GameState.Atlas:
						read.Atlas = AtlasSelection.From(select);
						break;
					case GameState.Map:
						read.Map = MapSelection.From(select);
						break;
					case GameState.Fight:
						read.Chosen = FightSelection.From(select);
						break;
					case GameState.Title:
						read.Title = TitleSelection.From(select);
						break;
				}
			}
			return read;
		}

		/// <summary>What an old game's state says, as a context: its place and scene, a fight's encounter, room, round, result and test fight, and a map's adventure and node as a run.</summary>
		public static GameContext FromState(GameState state)
		{
			if (state == null || state.Place == null)
			{
				return None;
			}
			GameContext read = new GameContext { Place = state.Place, Scene = state.Scene, FromOldState = true, StateFighting = state.Fighting, StateWaiting = state.Waiting };
			if (state.Place == GameState.Fight)
			{
				read.Fight = FightContext.FromState(state);
			}
			if (state.Adventure != null || state.Node != null)
			{
				JSONObject run = new JSONObject();
				if (state.Adventure != null)
				{
					run["adventure"] = state.Adventure;
				}
				if (state.Node != null)
				{
					run["node"] = state.Node;
				}
				read.Run = RunContext.From(run);
			}
			return read;
		}

		/// <summary>The state an old game would have sent for this context (for programs reading State when the game sends only context): its place, scene, run's adventure and node, fight's encounter, room, rooms, round, result, test fight and whether its fight proper began (a turn or a round), and the party (the fight's player side, else the atlas's or the run's).</summary>
		public JSONObject AsState()
		{
			JSONObject state = new JSONObject();
			state["type"] = "state";
			state["place"] = Place ?? "";
			if (Scene != null)
			{
				state["scene"] = Scene;
			}
			if (Run?.Adventure != null)
			{
				state["adventure"] = Run.Adventure.Id;
			}
			string node = Map?.Node ?? Run?.Node;
			if (node != null)
			{
				state["node"] = node;
			}
			if (Map != null)
			{
				state["waiting"] = Map.Waiting;
			}
			List<string> party = new List<string>();
			if (Fight != null)
			{
				state["encounter"] = Fight.Encounter ?? "";
				state["room"] = Fight.Room;
				state["rooms"] = Fight.Rooms;
				state["round"] = Fight.Round;
				state["result"] = Fight.Result ?? "none";
				state["testFight"] = Fight.TestFight;
				state["fighting"] = Fight.Fighting ?? (Fight.Round > 0 || Chosen?.TurnUnit != null);
				party.AddRange(Fight.Units.Where(u => u.Ally && u.Def != null).Select(u => u.Def));
			}
			else if (Atlas != null)
			{
				party.AddRange(Atlas.Party.Select(h => h.Id));
			}
			else if (Run != null)
			{
				party.AddRange(Run.Party.Select(h => h.Hero.Id));
			}
			if (party.Count > 0)
			{
				state["party"] = GameLink.List(party);
			}
			return state;
		}

		/// <summary>A context event's text without its type, to compare one with the next.</summary>
		private static string Comparable(JSONNode context)
		{
			JSONObject copy = new JSONObject();
			foreach (KeyValuePair<string, JSONNode> field in context.Linq)
			{
				if (field.Key != "type")
				{
					copy[field.Key] = field.Value;
				}
			}
			return copy.ToString();
		}

		/// <summary>A number of the game's as the program writes it (invariant culture).</summary>
		internal static string Number(float value)
		{
			return value.ToString("0.##", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>The kinds of fight action the game reports as each happens (an action event's kind).</summary>
	public static class GameActionKinds
	{
		/// <summary>A round started.</summary>
		public const string RoundStarted = "roundStarted";

		/// <summary>A unit's turn started.</summary>
		public const string TurnStarted = "turnStarted";

		/// <summary>A unit's turn ended.</summary>
		public const string TurnEnded = "turnEnded";

		/// <summary>A unit used an ability.</summary>
		public const string AbilityUsed = "abilityUsed";

		/// <summary>A unit took damage.</summary>
		public const string Damage = "damage";

		/// <summary>A unit was healed.</summary>
		public const string Heal = "heal";

		/// <summary>A status was put on a unit.</summary>
		public const string StatusOn = "statusOn";

		/// <summary>A status went off a unit.</summary>
		public const string StatusOff = "statusOff";

		/// <summary>A unit was defeated.</summary>
		public const string Died = "died";

		/// <summary>A unit came back.</summary>
		public const string Revived = "revived";

		/// <summary>A unit joined the fight.</summary>
		public const string Added = "added";

		/// <summary>A unit left the fight.</summary>
		public const string Removed = "removed";

		/// <summary>A unit took another's place.</summary>
		public const string Replaced = "replaced";

		/// <summary>A unit moved (a walk, a push, a jump, a teleport), once its move was over.</summary>
		public const string Moved = "moved";
	}

	/// <summary>One thing that happened in the fight, as the game's action event tells it: its kind (GameActionKinds), the round, the unit doing it (runtime id), the ability, the target (runtime id), an amount and its damage type (physical, magic, true), a status and its turns.</summary>
	public sealed class GameAction
	{
		/// <summary>What happened (GameActionKinds).</summary>
		public string Kind { get; private set; }

		/// <summary>The round it happened in (0 when not told).</summary>
		public int Round { get; private set; }

		/// <summary>The runtime id of the unit it is about (the one acting, or the one it happens to), or null.</summary>
		public string Unit { get; private set; }

		/// <summary>The ability used, or null.</summary>
		public string Ability { get; private set; }

		/// <summary>The runtime id of the unit acted on, or null.</summary>
		public string Target { get; private set; }

		/// <summary>The damage or healing, rounded.</summary>
		public int Amount { get; private set; }

		/// <summary>The damage's type (physical, magic, true), or null.</summary>
		public string DamageType { get; private set; }

		/// <summary>The status, or null.</summary>
		public string Status { get; private set; }

		/// <summary>The status's turns (0 when not told).</summary>
		public int Turns { get; private set; }

		/// <summary>The unit's unit id (def) when the game sent it, or null.</summary>
		public string Def { get; private set; }

		/// <summary>Replaced: the runtime id of the unit it took the place of, or null.</summary>
		public string Was { get; private set; }

		/// <summary>Moved: the hex it left, [q, r] of the room, or null.</summary>
		public int[] FromHex { get; private set; }

		/// <summary>Moved: the hex it reached, [q, r] of the room, or null.</summary>
		public int[] ToHex { get; private set; }

		/// <summary>Moved: how many hexes from where it left to where it reached (axial [q, r]), or -1 when either hex isn't told.</summary>
		public int Hexes
		{
			get
			{
				if (FromHex == null || ToHex == null)
				{
					return -1;
				}
				int q = ToHex[0] - FromHex[0];
				int r = ToHex[1] - FromHex[1];
				return (Math.Abs(q) + Math.Abs(r) + Math.Abs(q + r)) / 2;
			}
		}

		/// <summary>An action as the game's action event tells it.</summary>
		public static GameAction From(JSONNode action)
		{
			return new GameAction
			{
				Kind = GameState.Text(action["kind"]),
				Round = action["round"].AsInt,
				Unit = GameState.Text(action["unit"]),
				Ability = GameState.Text(action["ability"]),
				Target = GameState.Text(action["target"]),
				Amount = (int)Math.Round(action["amount"].AsFloat),
				DamageType = GameState.Text(action["damageType"]),
				Status = GameState.Text(action["status"]),
				Turns = action["turns"].AsInt,
				Def = GameState.Text(action["def"]),
				Was = GameState.Text(action["was"]),
				FromHex = HexOf(action["from"]),
				ToHex = HexOf(action["to"])
			};
		}

		/// <summary>A hex as the game sends it ([q, r]), or null when it isn't two numbers.</summary>
		private static int[] HexOf(JSONNode hex)
		{
			return hex != null && hex.IsArray && hex.Count == 2 ? new[] { hex[0].AsInt, hex[1].AsInt } : null;
		}
	}
}
