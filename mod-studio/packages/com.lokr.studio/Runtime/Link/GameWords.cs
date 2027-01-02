using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lokr.Studio
{
	/// <summary>A line of the Game panel's "Where the game is": its words, and what Mod Studio could open for it (a unit's character, by unit id, or an ability, by id, tried by a caster), when anything.</summary>
	public sealed class GameLine
	{
		/// <summary>Its words, in the language in use.</summary>
		public string Text;

		/// <summary>The unit (unit id) whose character "Edit this" opens, or null.</summary>
		public string Unit;

		/// <summary>The ability (id) "Edit this" opens, or null.</summary>
		public string Ability;

		/// <summary>The unit (unit id) that tries the ability, or null.</summary>
		public string Caster;

		/// <summary>The name of what it would open ("Edit" and it), or null.</summary>
		public string Name;

		/// <summary>The units a line lists (a party), each with its name, any of them Mod Studio could open ("Edit" and its name); empty for a line about one thing.</summary>
		public List<(string unit, string name)> Members = new List<(string, string)>();

		/// <summary>What waits for the player's click that the line says (Click through, or a book's replies, beside it), or null.</summary>
		public GameLayer Waiting;

		/// <summary>Which of the lines that come and go it is (in a fight FightSlot, TurnSlot, AimSlot, DetailsSlot, ResultSlot; anywhere LayerSlot), so the Game panel keeps a fight's rows whether they show or not, or the profile's (ProfileSlot, which the panel leaves out in a fight: the Game button says it); null for any other line.</summary>
		public string Slot;

		/// <summary>The fight's line: the encounter, room, round, test fight and seed.</summary>
		public const string FightSlot = "fight";

		/// <summary>The line of whose turn it is.</summary>
		public const string TurnSlot = "turn";

		/// <summary>The line of the ability being aimed.</summary>
		public const string AimSlot = "aim";

		/// <summary>The line of the unit whose details are open.</summary>
		public const string DetailsSlot = "details";

		/// <summary>The line of a fight's result once it is over.</summary>
		public const string ResultSlot = "result";

		/// <summary>A line of something else the game has open (its options menu, a message).</summary>
		public const string LayerSlot = "layer";

		/// <summary>The line of the profile the game plays on.</summary>
		public const string ProfileSlot = "profile";

		/// <summary>A line of words alone.</summary>
		public static GameLine Of(string text)
		{
			return new GameLine { Text = text };
		}
	}

	/// <summary>The running game in words, in the language in use, from what its link tells (GameContext, GameAction): the Game button's few words (Button: "Fight: combat_caveWolves room 2, round 3, Gerald's turn", "Atlas: roster, Gerald", "Map: forest, node 4", "Not running"), the panel's lines about where it is and what is open and chosen (Lines), a fight's units and the actions of its feed. Names come through GameNames (the game's ids when it has none).</summary>
	public static class GameWords
	{
		/// <summary>The Game button's words for the link as it is: another program has the game (GameLink.TakenBy), not running, starting (the program started the game), connecting, else Where and, once the game said it, the profile it plays on in a few words (ShortProfile of GameLink.RunSetup's).</summary>
		public static string Button(GameLink link, bool starting = false, string endedEncounter = null, string endedResult = null)
		{
			if (link == null || link.Status == LinkStatus.NotRunning)
			{
				return link?.TakenBy != null ? StudioText.Get("game.button.taken") : starting ? StudioText.Get("game.button.starting") : StudioText.Get("game.button.not_running");
			}
			if (link.Status == LinkStatus.Connecting)
			{
				return StudioText.Get("game.button.connecting");
			}
			string where = Where(link.Context, endedEncounter, endedResult);
			ActiveProfile profile = link.RunSetup.Profile;
			return profile.Known ? StudioText.Get("game.button.on_profile", ("where", where), ("profile", ShortProfile(profile))) : where;
		}

		/// <summary>A profile in a few words for the Game button, which has the window's width only: your own profile, the throwaway, a saved test profile's name in quotes.</summary>
		public static string ShortProfile(ActiveProfile profile)
		{
			switch (profile.Kind)
			{
				case ProfileKinds.Game:
					return StudioText.Get("game.button.profile_game");
				case ProfileKinds.Throwaway:
					return StudioText.Get("game.button.profile_throwaway");
				default:
					return StudioText.Get("game.button.profile_saved", ("name", profile.Name ?? ""));
			}
		}

		/// <summary>Where a context says the game is, in a few words with the most telling bits of what is chosen and open there, what waits for the player's click first (after a fight, how the last one ended: its fightEnded event's encounter and result).</summary>
		public static string Where(GameContext context, string endedEncounter = null, string endedResult = null)
		{
			List<string> about = new List<string>();
			string joined;
			switch (context?.Place)
			{
				case null:
					return StudioText.Get("game.place.connected");
				case GameState.Busy:
					return StudioText.Get("game.place.busy");
				case GameState.Title:
					if (context.Title != null && context.Title.ModsMenu && !context.Has(GameLayerKinds.ModsMenu))
					{
						about.Add(StudioText.Get("game.layer.mods_menu"));
					}
					joined = Joined(context, about);
					return joined == null ? StudioText.Get("game.place.title") : StudioText.Get("game.place.title_about", ("about", joined));
				case GameState.Atlas:
					AtlasAbout(context, about);
					joined = Joined(context, about);
					return joined == null ? StudioText.Get("game.place.atlas") : StudioText.Get("game.place.atlas_about", ("about", joined));
				case GameState.Map:
					MapAbout(context, about);
					joined = Joined(context, about);
					return joined == null ? StudioText.Get("game.place.map") : StudioText.Get("game.place.map_about", ("about", joined));
				case GameState.Fight:
					FightAbout(context, about);
					joined = Joined(context, about);
					if (joined == null)
					{
						return context.Fight != null && context.Fight.TestFight ? StudioText.Get("game.place.test_fight") : StudioText.Get("game.place.fight");
					}
					return context.Fight != null && context.Fight.TestFight ? StudioText.Get("game.place.test_fight_about", ("about", joined)) : StudioText.Get("game.place.fight_about", ("about", joined));
				case GameState.AfterFight:
					string ended = Ended(endedEncounter, endedResult);
					return ended == null ? StudioText.Get("game.place.after_fight") : StudioText.Get("game.place.after_fight_about", ("about", ended));
				case GameState.Other:
					joined = Joined(context, about);
					return joined == null ? StudioText.Get("game.place.other") : StudioText.Get("game.place.other_about", ("about", joined));
				default:
					return context.Place;
			}
		}

		/// <summary>A place's bits as the button says them: what waits for the player's click first ("a book is waiting for a click · forest, node 4"; the fight's result left out beside its victory or defeat sign), else the bits with the topmost layer over the screen; null when there is nothing to say.</summary>
		private static string Joined(GameContext context, List<string> about)
		{
			GameLayer waiting = context.Waiting;
			if (waiting == null)
			{
				GameLayer overlay = Named(context).LastOrDefault();
				if (overlay != null)
				{
					about.Add(Layer(overlay));
				}
				return about.Count == 0 ? null : StudioText.List(about);
			}
			if (GameClicks.KindOf(waiting) == GameClicks.Cinematic && context.Fight != null && (context.Fight.Result == "victory" || context.Fight.Result == "defeat"))
			{
				about.Remove(Result(context.Fight.Result));
			}
			string words = GameClicks.Words(context, waiting);
			return about.Count == 0 ? words : StudioText.Get("game.wait.then", ("waiting", words), ("about", StudioText.List(about)));
		}

		/// <summary>The panel's lines about where the game is: what is chosen there (with what Mod Studio could open for it), what is open, the run and the profile; for a game that sends no context, a line saying it tells less.</summary>
		public static List<GameLine> Lines(GameContext context)
		{
			List<GameLine> lines = new List<GameLine>();
			if (context == null || context.Place == null)
			{
				return lines;
			}
			GameLayer waiting = context.Waiting;
			if (waiting != null)
			{
				lines.Add(new GameLine { Text = Capitalized(GameClicks.Words(context, waiting)), Waiting = waiting });
			}
			switch (context.Place)
			{
				case GameState.Title:
					if (!context.FromOldState)
					{
						lines.Add(GameLine.Of(StudioText.Get("game.where.on_title")));
					}
					if (context.Title != null && context.Title.Slot > 0)
					{
						lines.Add(GameLine.Of(StudioText.Get("game.where.slot", ("slot", context.Title.Slot))));
					}
					if (context.Title != null && context.Title.ModsMenu)
					{
						lines.Add(GameLine.Of(StudioText.Get("game.where.mods_menu")));
					}
					break;
				case GameState.Atlas:
					AtlasLines(context, lines);
					break;
				case GameState.Map:
					MapLines(context, lines);
					break;
				case GameState.Fight:
					FightLines(context, lines);
					break;
			}
			foreach (GameLayer layer in Named(context).Where(l => l != waiting))
			{
				lines.Add(new GameLine { Text = StudioText.Get("game.where.open", ("what", LayerDetail(layer))), Slot = GameLine.LayerSlot });
			}
			if (context.Run != null && context.Place != GameState.Map && context.Run.Adventure != null)
			{
				lines.Add(GameLine.Of(StudioText.Get("game.where.run", ("adventure", GameNames.Adventure(context.Run.Adventure)))));
			}
			if (context.Profile != null)
			{
				lines.Add(new GameLine { Text = Profile(context.Profile), Slot = GameLine.ProfileSlot });
			}
			if (context.FromOldState)
			{
				lines.Add(GameLine.Of(StudioText.Get("game.where.old_game")));
			}
			return lines;
		}

		/// <summary>One of the run's events in words: a run started (its adventure, seed and the node it starts at), a node or stop reached (its quest, and whether the quest plays there), the run won or lost.</summary>
		public static string RunEvent(RunEvent happened)
		{
			if (happened == null)
			{
				return "";
			}
			string adventure = GameNames.AdventureById(happened.Adventure);
			switch (happened.Kind)
			{
				case RunEventKinds.Started:
					return happened.Seed == null ? StudioText.Get("game.run.started", ("adventure", adventure), ("node", NodeName(happened.Node))) : StudioText.Get("game.run.started_seed", ("adventure", adventure), ("seed", happened.Seed), ("node", NodeName(happened.Node)));
				case RunEventKinds.Reached:
					string where = happened.Stop ? StudioText.Get("game.run.stop", ("where", Node(happened.Node))) : NodeName(happened.Node);
					return happened.Quest == null ? StudioText.Get("game.run.reached", ("node", where)) : happened.Plays ? StudioText.Get("game.run.reached_quest", ("node", where), ("quest", happened.Quest)) : StudioText.Get("game.run.reached_quiet", ("node", where), ("quest", happened.Quest));
				case RunEventKinds.Ended:
					return happened.Won ? StudioText.Get("game.run.won", ("adventure", adventure)) : StudioText.Get("game.run.lost", ("adventure", adventure));
				default:
					return happened.Kind ?? "";
			}
		}

		/// <summary>A unit of the fight by name, by its runtime id (the context's unit, numbered in the fight's order when others share its name: "Orc Warrior 2"; one gone from the fight by the name it had, when known; else "unit 12").</summary>
		public static string UnitName(GameContext context, string unit, IReadOnlyDictionary<string, string> known = null)
		{
			FightUnit found = context?.Fight?.Unit(unit);
			if (found == null)
			{
				if (unit != null && known != null && known.TryGetValue(unit, out string had) && !string.IsNullOrEmpty(had))
				{
					return had;
				}
				return unit == null ? "" : StudioText.Get("game.action.unit_id", ("id", unit));
			}
			string name = GameNames.Of(found);
			List<FightUnit> namesakes = context.Fight.Units.Where(u => GameNames.Of(u) == name).ToList();
			return namesakes.Count > 1 ? StudioText.Get("game.unit.numbered", ("name", name), ("number", namesakes.IndexOf(found) + 1)) : name;
		}

		/// <summary>A fight's unit's numbers in words: health, armor and actions with their maxima (armor and actions when it has them), defeated when it is.</summary>
		public static string Stats(FightUnit unit)
		{
			if (unit.Defeated)
			{
				return StudioText.Get("game.unit.defeated");
			}
			List<string> parts = new List<string> { StudioText.Get("game.unit.health", ("health", unit.Health), ("most", unit.HealthMax)) };
			if (unit.ArmorMax > 0 || unit.Armor > 0)
			{
				parts.Add(StudioText.Get("game.unit.armor", ("armor", unit.Armor), ("most", unit.ArmorMax)));
			}
			if (unit.ApMax > 0)
			{
				parts.Add(StudioText.Get("game.unit.actions", ("actions", unit.Ap), ("most", unit.ApMax)));
			}
			return string.Join(StudioText.Get("game.unit.separator"), parts);
		}

		/// <summary>A fight's unit's statuses in words ("stunned (2)"), or "" when it has none.</summary>
		public static string Statuses(FightUnit unit)
		{
			return StudioText.List(unit.Statuses.Select(Status));
		}

		/// <summary>A status in words: its name, with its turns left when told ("stun (1 turn left)"), or "for good" for one put on for good (its turns below 0).</summary>
		public static string Status(FightStatus status)
		{
			string name = GameNames.Status(status.Id);
			return status.Turns > 0 ? StudioText.Plural("game.unit.status_left", status.Turns, ("status", name)) : status.Turns < 0 ? StudioText.Get("game.unit.status_for_good", ("status", name)) : name;
		}

		/// <summary>A text with its first letter capitalised (a list of pieces shown as a line; what comes before its first letter or digit, such as an opening bracket, kept as it is).</summary>
		public static string Capitalized(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return "";
			}
			int first = 0;
			while (first < text.Length && !char.IsLetterOrDigit(text[first]))
			{
				first++;
			}
			return first >= text.Length ? text : text.Substring(0, first) + char.ToUpperInvariant(text[first]) + text.Substring(first + 1);
		}

		/// <summary>A unit's side and who plays it, in words ("your side, played by the AI"); a unit no one plays as a neutral one (control neutral, as villagers: the game tells it since 2026-12-24) is "neutral" alone, and so is a neutral unit an older game says the player plays (it moved neutral units itself, whatever it reported), unless the AI or no one plays it.</summary>
		public static string SideAndControl(FightUnit unit)
		{
			string side = unit.Side == FightSides.Player ? StudioText.Get("game.unit.side_player") : unit.Side == FightSides.Neutral ? StudioText.Get("game.unit.side_neutral") : StudioText.Get("game.unit.side_enemy");
			if (unit.Control == FightSides.Neutral)
			{
				return unit.Side == FightSides.Neutral ? side : StudioText.Get("game.unit.side_control", ("side", side), ("control", StudioText.Get("game.unit.control_neutral")));
			}
			if (unit.Side == FightSides.Neutral && (unit.Control == null || unit.Control == FightSides.Player))
			{
				return side;
			}
			return StudioText.Get("game.unit.side_control", ("side", side), ("control", Controller(unit.Control)));
		}

		/// <summary>Who plays a unit (FightSides' player, ai or passive), in words.</summary>
		public static string Controller(string control)
		{
			switch (control)
			{
				case FightSides.Player:
					return StudioText.Get("game.unit.control_player");
				case FightSides.Passive:
					return StudioText.Get("game.unit.control_passive");
				default:
					return StudioText.Get("game.unit.control_ai");
			}
		}

		/// <summary>An action of the fight in words, its units named from the context, a unit gone from it by the name it had there (known: GameLink.UnitNames), else by the unit id the action names ("Gerald used Slash on Orc warrior", "Orc warrior took 12 physical damage", "Orc warrior walked 2 hexes": a move on its own turn, turnUnit, is a walk; "Bog Knight took Gerald's place"), or null for a kind it doesn't know, a move that went nowhere, or a status the game keeps to itself (one without a name, which the game never shows).</summary>
		public static string Action(GameAction action, GameContext context, string turnUnit = null, IReadOnlyDictionary<string, string> known = null)
		{
			bool gone = context?.Fight?.Unit(action.Unit) == null;
			string had = gone && action.Unit != null && known != null && known.TryGetValue(action.Unit, out string kept) ? kept : null;
			string unit = gone && had == null && action.Def != null ? GameNames.Unit(action.Def, null) ?? action.Def : UnitName(context, action.Unit, known);
			string target = action.Target != null ? UnitName(context, action.Target, known) : unit;
			switch (action.Kind)
			{
				case GameActionKinds.Moved:
					int hexes = action.Hexes;
					if (hexes == 0)
					{
						return null;
					}
					if (hexes < 0)
					{
						return StudioText.Get("game.action.moved_somewhere", ("unit", unit));
					}
					return action.Unit != null && action.Unit == turnUnit ? StudioText.Plural("game.action.walked", hexes, ("unit", unit)) : StudioText.Plural("game.action.was_moved", hexes, ("unit", unit));
				case GameActionKinds.RoundStarted:
					return StudioText.Get("game.action.round", ("round", action.Round));
				case GameActionKinds.TurnStarted:
					return StudioText.Get("game.action.turn", ("unit", unit));
				case GameActionKinds.TurnEnded:
					return StudioText.Get("game.action.turn_ended", ("unit", unit));
				case GameActionKinds.AbilityUsed:
					return action.Target != null && action.Target != action.Unit ? StudioText.Get("game.action.used_on", ("unit", unit), ("ability", GameNames.Ability(action.Ability)), ("target", target)) : StudioText.Get("game.action.used", ("unit", unit), ("ability", GameNames.Ability(action.Ability)));
				case GameActionKinds.Damage:
					switch (action.DamageType)
					{
						case "physical":
							return StudioText.Get("game.action.damage_physical", ("target", target), ("amount", action.Amount));
						case "magic":
							return StudioText.Get("game.action.damage_magic", ("target", target), ("amount", action.Amount));
						case "true":
							return StudioText.Get("game.action.damage_true", ("target", target), ("amount", action.Amount));
						default:
							return StudioText.Get("game.action.damage", ("target", target), ("amount", action.Amount));
					}
				case GameActionKinds.Heal:
					return StudioText.Get("game.action.heal", ("target", target), ("amount", action.Amount));
				case GameActionKinds.StatusOn:
					if (GameNames.Named(action.Status) == null)
					{
						return null;
					}
					return action.Turns > 0 ? StudioText.Plural("game.action.status_on", action.Turns, ("target", target), ("status", GameNames.Status(action.Status))) : StudioText.Get("game.action.status_on_lasting", ("target", target), ("status", GameNames.Status(action.Status)));
				case GameActionKinds.StatusOff:
					if (GameNames.Named(action.Status) == null)
					{
						return null;
					}
					return StudioText.Get("game.action.status_off", ("target", target), ("status", GameNames.Status(action.Status)));
				case GameActionKinds.Died:
					return StudioText.Get("game.action.died", ("unit", target));
				case GameActionKinds.Revived:
					return StudioText.Get("game.action.revived", ("unit", target));
				case GameActionKinds.Added:
					return StudioText.Get("game.action.added", ("unit", unit));
				case GameActionKinds.Removed:
					return StudioText.Get("game.action.removed", ("unit", unit));
				case GameActionKinds.Replaced:
					return StudioText.Get("game.action.replaced", ("unit", unit), ("target", action.Was != null ? UnitName(context, action.Was, known) : target));
				default:
					return null;
			}
		}

		/// <summary>Where a map node is, in plain words: "at Woods 1" for a node, "between Woods 1 and Woods 2" for one on the way between two (its id "woods1-woods2"), "at node 4" for a node named by a number.</summary>
		public static string Node(string node)
		{
			if (string.IsNullOrWhiteSpace(node))
			{
				return node ?? "";
			}
			string[] ends = node.Split('-');
			if (ends.Length == 2 && ends[0].Length > 0 && ends[1].Length > 0)
			{
				return StudioText.Get("game.node.between", ("from", NodeName(ends[0])), ("to", NodeName(ends[1])));
			}
			return StudioText.Get("game.node.at", ("node", NodeName(node)));
		}

		/// <summary>A map node's id as a name: its words spaced and capitalised ("woods1" is "Woods 1"; "preStore1-zog4" is "Pre Store 1 Zog 4"), "node 4" for a number alone.</summary>
		public static string NodeName(string node)
		{
			if (string.IsNullOrWhiteSpace(node))
			{
				return node ?? "";
			}
			if (node.All(char.IsDigit))
			{
				return StudioText.Get("game.node.number", ("node", node));
			}
			string words = EncounterWords.Spaced(node);
			return words.Length == 0 ? node : char.ToUpperInvariant(words[0]) + words.Substring(1);
		}

		/// <summary>A speed in words ("2×").</summary>
		public static string Speed(float speed)
		{
			return StudioText.Get("game.controls.speed_value", ("speed", GameContext.Number(speed)));
		}

		/// <summary>The atlas's most telling bits: the roster and the hero it shows, the slot being chosen, or the adventure brief open.</summary>
		private static void AtlasAbout(GameContext context, List<string> about)
		{
			AtlasSelection atlas = context.Atlas;
			if (atlas == null)
			{
				return;
			}
			if (atlas.RosterHero != null)
			{
				about.Add(StudioText.Get("game.atlas.roster_hero", ("hero", GameNames.Hero(atlas.RosterHero))));
			}
			else if (atlas.Roster || context.HasWindow("UIHeroRoom"))
			{
				about.Add(StudioText.Get("game.atlas.roster"));
			}
			if (atlas.ChoosingSlot)
			{
				about.Add(StudioText.Get("game.atlas.choosing_slot"));
			}
			if (atlas.BriefAdventure != null)
			{
				about.Add(StudioText.Get("game.atlas.brief", ("adventure", GameNames.Adventure(atlas.BriefAdventure))));
			}
			if (atlas.Arena)
			{
				about.Add(StudioText.Get("game.atlas.arena"));
			}
			if (atlas.Achievements)
			{
				about.Add(StudioText.Get("game.atlas.achievements"));
			}
		}

		/// <summary>The map's most telling bits: the adventure, the node, and the hero whose details are open.</summary>
		private static void MapAbout(GameContext context, List<string> about)
		{
			if (context.Run?.Adventure != null)
			{
				about.Add(GameNames.Adventure(context.Run.Adventure));
			}
			string node = context.Map?.Node ?? context.Run?.Node;
			if (node != null)
			{
				about.Add(Node(node));
			}
			if (context.FromOldState ? context.StateWaiting : context.Map != null && context.Map.Waiting)
			{
				about.Add(StudioText.Get("game.map.waiting"));
			}
		}

		/// <summary>The fight's most telling bits: its encounter (and room, when it has several), its round, whose turn it is or how it ended, paused.</summary>
		private static void FightAbout(GameContext context, List<string> about)
		{
			FightContext fight = context.Fight;
			if (fight == null)
			{
				return;
			}
			if (fight.Encounter != null)
			{
				string encounter = GameNames.Encounter(fight.Encounter);
				about.Add(fight.Rooms > 1 ? StudioText.Get("game.fight.encounter_room", ("encounter", encounter), ("room", fight.Room)) : encounter);
			}
			if (fight.Over)
			{
				string result = Result(fight.Result);
				if (result != null)
				{
					about.Add(result);
				}
				return;
			}
			if (fight.Round > 0)
			{
				about.Add(StudioText.Get("game.fight.round", ("round", fight.Round)));
			}
			FightUnit turn = context.Fight.Unit(context.Chosen?.TurnUnit);
			bool hasTurn = turn != null || context.Chosen?.TurnDef != null;
			if (hasTurn)
			{
				about.Add(StudioText.Get("game.fight.turn", ("unit", turn != null ? GameNames.Of(turn) : GameNames.Unit(context.Chosen.TurnDef, null) ?? context.Chosen.TurnDef)));
			}
			else if (context.FromOldState ? !context.StateFighting : !(fight.Fighting ?? fight.Round > 0))
			{
				about.Add(StudioText.Get("game.fight.starting"));
			}
			if (fight.Paused)
			{
				about.Add(StudioText.Get("game.fight.paused"));
			}
		}

		/// <summary>The class of the map's own cinematic layer: the map playing one of its events (a move, a book, the battle results), not a cutscene to watch.</summary>
		public const string MapEventClass = "NewMapManagerComponent";

		/// <summary>The class of the map's battle results window (its rewards, closed with Done in the game).</summary>
		public const string ResultsClass = "UIRewardsPanel";

		/// <summary>Whether a layer is the map playing one of its events.</summary>
		public static bool MapEvent(GameLayer layer)
		{
			return layer != null && layer.Kind == GameLayerKinds.Cinematic && layer.Class == MapEventClass;
		}

		/// <summary>Whether a layer is the map's battle results.</summary>
		public static bool Results(GameLayer layer)
		{
			return layer != null && layer.Kind == GameLayerKinds.Window && layer.Class == ResultsClass;
		}

		/// <summary>The layers of a context worth naming, bottom to top: what isn't one of the game's windows, and the battle results; the map's own event left out while anything it shows (a book, a comic, the battle results, whatever waits for a click) is there.</summary>
		public static List<GameLayer> Named(GameContext context)
		{
			List<GameLayer> named = context.Layers.Where(l => l.Kind != null && (l.Kind != GameLayerKinds.Window || Results(l))).ToList();
			if (context.Waiting != null || named.Any(l => !MapEvent(l)))
			{
				named.RemoveAll(MapEvent);
			}
			return named;
		}

		/// <summary>A layer's kind in a word or two (the map's own event and its battle results by what they are).</summary>
		private static string Layer(GameLayer layer)
		{
			if (MapEvent(layer))
			{
				return StudioText.Get("game.layer.map_event");
			}
			if (Results(layer))
			{
				return StudioText.Get("game.layer.battle_results");
			}
			switch (layer.Kind)
			{
				case GameLayerKinds.Options:
					return StudioText.Get("game.layer.options");
				case GameLayerKinds.Modal:
					return StudioText.Get("game.layer.modal");
				case GameLayerKinds.Dialog:
					return StudioText.Get("game.layer.dialog");
				case GameLayerKinds.Comic:
					return StudioText.Get("game.layer.comic");
				case GameLayerKinds.Cinematic:
					return StudioText.Get("game.layer.cinematic");
				case GameLayerKinds.ModsMenu:
					return StudioText.Get("game.layer.mods_menu");
				case GameLayerKinds.BugReport:
					return StudioText.Get("game.layer.bug_report");
				case GameLayerKinds.Developer:
					return StudioText.Get("game.layer.developer");
				case GameLayerKinds.Loading:
					return StudioText.Get("game.layer.loading");
				case GameLayerKinds.TestFightEnd:
					return StudioText.Get("game.layer.test_fight_end");
				default:
					return StudioText.Get("game.layer.other");
			}
		}

		/// <summary>A layer with what its kind tells: the settings' sub-panel, the dialog's id, node and answers, the comic's name, whether a cutscene can be skipped, how the battle results close.</summary>
		private static string LayerDetail(GameLayer layer)
		{
			string kind = Layer(layer);
			if (Results(layer))
			{
				return StudioText.Get("game.layer.with", ("what", kind), ("detail", StudioText.Get("game.layer.results_done")));
			}
			switch (layer.Kind)
			{
				case GameLayerKinds.Options:
					string panel = layer.Panel == "language" ? StudioText.Get("game.layer.panel_language") : layer.Panel == "video" ? StudioText.Get("game.layer.panel_video") : layer.Panel == "controller" ? StudioText.Get("game.layer.panel_controller") : null;
					return panel == null ? kind : StudioText.Get("game.layer.with", ("what", kind), ("detail", panel));
				case GameLayerKinds.Dialog:
					if (layer.Dialog == null)
					{
						return kind;
					}
					string node = layer.Node == null ? layer.Dialog : StudioText.Get("game.layer.dialog_node", ("dialog", layer.Dialog), ("node", layer.Node));
					return StudioText.Get("game.layer.with", ("what", kind), ("detail", layer.Answers > 0 ? StudioText.Plural("game.layer.dialog_answers", layer.Answers, ("dialog", node)) : node));
				case GameLayerKinds.Comic:
					return layer.Name == null ? kind : StudioText.Get("game.layer.with", ("what", kind), ("detail", layer.Name));
				case GameLayerKinds.Cinematic:
					return layer.Skippable && !MapEvent(layer) ? StudioText.Get("game.layer.with", ("what", kind), ("detail", StudioText.Get("game.layer.skippable"))) : kind;
				default:
					return kind;
			}
		}

		/// <summary>The atlas's lines: the roster's hero, the slot being chosen, the party (each a hero Mod Studio could open), the brief.</summary>
		private static void AtlasLines(GameContext context, List<GameLine> lines)
		{
			AtlasSelection atlas = context.Atlas;
			if (atlas == null)
			{
				return;
			}
			if (atlas.Page != null && atlas.Pages.Count > 1)
			{
				lines.Add(GameLine.Of(StudioText.Get("game.where.atlas_page", ("atlas", GameNames.Atlas(atlas.Page)), ("page", atlas.Pages.ToList().IndexOf(atlas.Page) + 1), ("pages", atlas.Pages.Count))));
			}
			if (atlas.RosterHero != null)
			{
				string hero = GameNames.Hero(atlas.RosterHero);
				string text = atlas.SlotFor == null ? StudioText.Get("game.where.roster_hero", ("hero", hero)) : StudioText.Get("game.where.roster_hero_slot", ("hero", hero), ("slot", Slot(atlas.SlotFor)));
				lines.Add(new GameLine { Text = text, Unit = atlas.RosterHero.Id, Name = hero });
				if (atlas.ChoosingSlot)
				{
					lines.Add(GameLine.Of(StudioText.Get("game.where.choosing_slot", ("hero", hero))));
				}
			}
			else if (atlas.Roster)
			{
				lines.Add(GameLine.Of(StudioText.Get("game.where.roster")));
			}
			if (atlas.Party.Count > 0)
			{
				GameLine party = new GameLine();
				party.Members.AddRange(atlas.Party.Select(h => (h.Id, GameNames.Hero(h))));
				party.Text = StudioText.Get("game.where.party", ("heroes", StudioText.List(party.Members.Select(m => m.name))));
				lines.Add(party);
			}
			if (atlas.BriefAdventure != null)
			{
				string adventure = GameNames.Adventure(atlas.BriefAdventure);
				lines.Add(GameLine.Of(atlas.BriefDifficulty == null ? StudioText.Get("game.where.brief", ("adventure", adventure)) : StudioText.Get("game.where.brief_difficulty", ("adventure", adventure), ("difficulty", atlas.BriefDifficulty))));
			}
			if (atlas.Arena)
			{
				lines.Add(GameLine.Of(StudioText.Get("game.where.arena")));
			}
			if (atlas.Achievements)
			{
				lines.Add(GameLine.Of(StudioText.Get("game.where.achievements")));
			}
		}

		/// <summary>The map's lines: the adventure and node with its ways on, the node clicked first, the hero whose details are open (and their skill picker), the item being used, the run's loot, the party with levels.</summary>
		private static void MapLines(GameContext context, List<GameLine> lines)
		{
			RunContext run = context.Run;
			MapSelection map = context.Map;
			string node = map?.Node ?? run?.Node;
			int ways = map != null && map.Ways.Count > 0 ? map.Ways.Count : run?.Ways.Count ?? 0;
			string adventure = run?.Adventure != null ? GameNames.Adventure(run.Adventure) : null;
			if (adventure != null || node != null)
			{
				string where = node == null ? StudioText.Get("game.where.adventure", ("adventure", adventure)) : adventure == null ? StudioText.Get("game.where.node", ("node", Node(node))) : StudioText.Get("game.where.adventure_node", ("adventure", adventure), ("node", Node(node)));
				lines.Add(GameLine.Of(ways > 0 ? StudioText.Plural("game.where.ways", ways, ("where", where)) : where));
			}
			if (map != null && map.Waiting)
			{
				lines.Add(GameLine.Of(StudioText.Get("game.where.waiting")));
			}
			if (map?.Clicked != null)
			{
				lines.Add(GameLine.Of(StudioText.Get("game.where.clicked", ("node", NodeName(map.Clicked)))));
			}
			if (map?.HeroDetails != null)
			{
				string hero = GameNames.Hero(map.HeroDetails);
				lines.Add(new GameLine { Text = map.SkillPicker ? StudioText.Get("game.where.details_picking", ("hero", hero)) : StudioText.Get("game.where.details", ("hero", hero)), Unit = map.HeroDetails.Id, Name = hero });
			}
			if (map?.UsingItem != null)
			{
				lines.Add(GameLine.Of(map.UsingOn == null ? StudioText.Get("game.where.using", ("item", map.UsingItem.Id)) : StudioText.Get("game.where.using_on", ("item", map.UsingItem.Id), ("hero", GameNames.Hero(map.UsingOn)))));
			}
			if (run != null && (run.Gold > 0 || run.Gems > 0 || run.Food > 0 || run.Fame > 0 || run.Stars > 0 || run.Xp > 0))
			{
				lines.Add(GameLine.Of(StudioText.Get("game.where.loot", ("gold", run.Gold), ("gems", run.Gems), ("food", run.Food), ("fame", run.Fame), ("stars", run.Stars), ("xp", run.Xp))));
			}
			if (run != null)
			{
				List<string> setup = new List<string>();
				if (run.Difficulty != null)
				{
					setup.Add(StudioText.Get("game.where.difficulty", ("difficulty", run.Difficulty)));
				}
				if (run.Seed != null)
				{
					setup.Add(StudioText.Get("game.where.seed", ("seed", run.Seed)));
				}
				if (run.Choices > 0)
				{
					setup.Add(StudioText.Plural("game.where.choices", run.Choices));
				}
				if (run.Items.Count > 0)
				{
					setup.Add(StudioText.Plural("game.where.items", run.Items.Count));
				}
				if (setup.Count > 0)
				{
					lines.Add(GameLine.Of(Capitalized(StudioText.List(setup))));
				}
			}
			foreach (RunHero hero in run?.Party ?? new RunHero[0])
			{
				string name = hero.Hero.Name != null || hero.Unit == null ? GameNames.Hero(hero.Hero) : GameNames.Unit(hero.Unit, null) ?? GameNames.Hero(hero.Hero);
				string text = hero.Xp > 0 ? StudioText.Get("game.where.party_level", ("hero", name), ("level", Math.Max(1, hero.Level)), ("xp", hero.Xp)) : StudioText.Get("game.where.party_level_only", ("hero", name), ("level", Math.Max(1, hero.Level)));
				lines.Add(new GameLine { Text = text, Unit = hero.Unit ?? hero.Hero.Id, Name = name });
			}
		}

		/// <summary>The fight's lines: its encounter, room, round and seed; once its end is decided, its result alone; else whose turn it is, the ability being aimed (and what it would hit), the unit whose details are open, whether it waits for the player.</summary>
		private static void FightLines(GameContext context, List<GameLine> lines)
		{
			FightContext fight = context.Fight;
			FightSelection chosen = context.Chosen;
			if (fight == null)
			{
				return;
			}
			string encounter = fight.Encounter == null ? StudioText.Get("game.where.the_fight") : GameNames.Encounter(fight.Encounter);
			string room = fight.Rooms > 1 ? StudioText.Get("game.where.room", ("room", fight.Room), ("rooms", fight.Rooms)) : "";
			string round = fight.Round > 0 ? StudioText.Get("game.where.round", ("round", fight.Round)) : "";
			string test = fight.TestFight ? StudioText.Get("game.where.test") : "";
			string seed = fight.Seed != null ? StudioText.Get("game.where.seed_slot", ("seed", fight.Seed)) : "";
			lines.Add(new GameLine { Text = StudioText.Get("game.where.fight", ("encounter", encounter), ("room", room), ("round", round), ("test", test), ("seed", seed)), Slot = GameLine.FightSlot });
			if (fight.Over)
			{
				lines.Add(new GameLine { Text = Capitalized(Result(fight.Result) ?? fight.Result), Slot = GameLine.ResultSlot });
				return;
			}
			FightUnit turn = fight.Unit(chosen?.TurnUnit);
			if (turn != null)
			{
				string name = UnitName(context, turn.Unit);
				lines.Add(new GameLine { Text = chosen.Input && !fight.Over ? StudioText.Get("game.where.turn_waiting", ("unit", name)) : StudioText.Get("game.where.turn", ("unit", name)), Unit = turn.Def, Name = name, Slot = GameLine.TurnSlot });
			}
			if (chosen?.AimAbility != null)
			{
				string ability = GameNames.Ability(chosen.AimAbility);
				string at = chosen.AimUnit != null ? UnitName(context, chosen.AimUnit) : chosen.AimsAtHex ? AimedHex(context, chosen.AimHex, turn) : null;
				string aim = at == null ? StudioText.Get("game.where.aiming", ("ability", ability)) : StudioText.Get("game.where.aiming_at", ("ability", ability), ("at", at));
				List<string> would = new List<string>();
				if (chosen.WouldHit.Count > 1 || (chosen.WouldHit.Count == 1 && chosen.WouldHit[0] != chosen.AimUnit))
				{
					would.Add(StudioText.Plural("game.where.would_hit", chosen.WouldHit.Count, ("units", StudioText.List(chosen.WouldHit.Select(u => UnitName(context, u))))));
				}
				if (chosen.Chance >= 0f)
				{
					would.Add(StudioText.Get("game.where.chance", ("chance", Percent(chosen.Chance * 100f))));
				}
				lines.Add(new GameLine { Text = would.Count == 0 ? aim : StudioText.Get("game.where.aim_would", ("aim", aim), ("would", StudioText.List(would))), Ability = chosen.AimAbility, Caster = turn?.Def, Name = ability, Slot = GameLine.AimSlot });
			}
			FightUnit details = fight.Unit(chosen?.Details);
			if (details != null && details != turn)
			{
				string named = UnitName(context, details.Unit);
				lines.Add(new GameLine { Text = StudioText.Get("game.where.details_unit", ("unit", named)), Unit = details.Def, Name = named, Slot = GameLine.DetailsSlot });
			}
		}

		/// <summary>A hex aimed at, in plain words: the unit standing there by name, else an empty hex (the board's coordinates mean nothing to a player); null for the hex of the unit aiming (whose turn it is: the game's aim before the player points anywhere), so nothing is said of where.</summary>
		private static string AimedHex(GameContext context, (int x, int y) hex, FightUnit aiming)
		{
			FightUnit there = context.Fight?.Units.FirstOrDefault(u => !u.Defeated && u.Hex != null && u.Hex.Length == 2 && u.Hex[0] == hex.x && u.Hex[1] == hex.y);
			if (there != null && aiming != null && there.Unit == aiming.Unit)
			{
				return null;
			}
			return there != null ? UnitName(context, there.Unit) : StudioText.Get("game.where.empty_hex");
		}

		/// <summary>A profile in words: the player's own, the throwaway test profile, or a saved test profile by name.</summary>
		private static string Profile(ProfileContext profile)
		{
			switch (profile.Kind)
			{
				case ProfileContext.Throwaway:
					return StudioText.Get("game.where.profile_throwaway");
				case ProfileContext.Saved:
					return StudioText.Get("game.where.profile_saved", ("name", profile.Name ?? ""));
				default:
					return StudioText.Get("game.where.profile_game");
			}
		}

		/// <summary>A party slot (legend, left, right), in words.</summary>
		private static string Slot(string slot)
		{
			switch (slot)
			{
				case "legend":
					return StudioText.Get("game.atlas.slot_legend");
				case "left":
					return StudioText.Get("game.atlas.slot_left");
				case "right":
					return StudioText.Get("game.atlas.slot_right");
				default:
					return slot;
			}
		}

		/// <summary>A fight's result in a word or two, or null for none.</summary>
		private static string Result(string result)
		{
			switch (result)
			{
				case "victory":
					return StudioText.Get("game.fight.won");
				case "defeat":
					return StudioText.Get("game.fight.lost");
				case "leftToMap":
					return StudioText.Get("game.fight.left");
				case "stopped":
					return StudioText.Get("game.fight.stopped");
				default:
					return null;
			}
		}

		/// <summary>How the last fight ended, in words ("won combat_caveWolves"), or null when not told.</summary>
		private static string Ended(string encounter, string result)
		{
			string what = encounter == null ? StudioText.Get("game.where.the_fight") : GameNames.Encounter(encounter);
			switch (result)
			{
				case "victory":
					return StudioText.Get("game.ended.won", ("encounter", what));
				case "defeat":
					return StudioText.Get("game.ended.lost", ("encounter", what));
				case "leftToMap":
					return StudioText.Get("game.ended.left", ("encounter", what));
				case "stopped":
					return StudioText.Get("game.ended.stopped", ("encounter", what));
				default:
					return null;
			}
		}

		/// <summary>A percentage rounded to a whole number.</summary>
		private static string Percent(float percent)
		{
			return ((int)Math.Round(percent)).ToString(CultureInfo.InvariantCulture);
		}
	}
}
