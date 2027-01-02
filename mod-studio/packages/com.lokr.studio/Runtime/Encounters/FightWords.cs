using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Game.Encounters;

namespace Lokr.Studio.Encounters
{
	/// <summary>An encounter file's parts in a modder's words and made as the game reads them (the game's encounter-json.md): its spawns (who, where, which side, who plays it, its name for steps, when it arrives: at the start, in a round, when a step brings it, or just scenery; one of a group by weight), its sleeping enemy groups, how it ends (its rules), its events and cinematics by when they play, its camera and its music; read with every key guarded (HasKey), so reading never makes one.</summary>
	public static class FightWords
	{
		/// <summary>The sides a spawn can fight on, in the game's words.</summary>
		public static readonly string[] Sides = { "BadSide", "GoodSide", "OwnSide" };

		/// <summary>Who plays a spawn, in the game's words.</summary>
		public static readonly string[] Controls = { "AI", "Player", "Passive" };

		/// <summary>When a spawn arrives: at the start, in a round (a wave), when a step brings it (held), or it is just scenery (decorative).</summary>
		public static readonly string[] Arrivals = { "start", "round", "held", "decorative" };

		/// <summary>The rules' kinds, as the screen offers them: every enemy beaten (the game's own), a boss beaten, lasting rounds, reaching a place, the party beaten by a round, a unit kept alive, C#.</summary>
		public static readonly string[] RuleKinds = { "sideWipedOut", "defeat", "surviveRounds", "reach", "roundLimit", "protect", "hook" };

		/// <summary>The events a handler can be for, in the game's order.</summary>
		public static readonly string[] Events = { EncounterEventHandler.FightStart, EncounterEventHandler.RoundStart, EncounterEventHandler.RoundEnd, EncounterEventHandler.TurnStart, EncounterEventHandler.TurnEnd, EncounterEventHandler.UnitDied, EncounterEventHandler.UnitSpawned, EncounterEventHandler.HealthBelow, EncounterEventHandler.Reached, EncounterEventHandler.Won, EncounterEventHandler.Lost };

		/// <summary>The roles every fight has (FightRoles): the party, the legend, each seat, and the sides.</summary>
		public static readonly string[] FightRoleNames = { "party", "party.legend", "party.1", "party.2", "party.3", "party.4" };

		/// <summary>A step kind the screen offers (FightSteps.Kinds' id), in words.</summary>
		public static string StepKindName(string id)
		{
			switch (id)
			{
				case "say": return StudioText.Get("encounters.step.kind.say");
				case "move": return StudioText.Get("encounters.step.kind.move");
				case "camera": return StudioText.Get("encounters.step.kind.camera");
				case "shake": return StudioText.Get("encounters.step.kind.shake");
				case "effect": return StudioText.Get("encounters.step.kind.effect");
				case "music": return StudioText.Get("encounters.step.kind.music");
				case "wait": return StudioText.Get("encounters.step.kind.wait");
				case "dialog": return StudioText.Get("encounters.step.kind.dialog");
				case "bring": return StudioText.Get("encounters.step.kind.bring");
				case "wake": return StudioText.Get("encounters.step.kind.wake");
				case "scenery": return StudioText.Get("encounters.step.kind.scenery");
				case "piece": return StudioText.Get("encounters.step.kind.piece");
				case "sound": return StudioText.Get("encounters.step.kind.sound");
				case "win": return StudioText.Get("encounters.step.kind.win");
				case "lose": return StudioText.Get("encounters.step.kind.lose");
				case "in_order": return StudioText.Get("encounters.step.kind.in_order");
				case "together": return StudioText.Get("encounters.step.kind.together");
				default: return StudioText.Get("encounters.step.kind.csharp");
			}
		}

		/// <summary>A rule's kind (RuleKinds) as the screen offers to add it, in words.</summary>
		public static string RuleKindName(string kind)
		{
			switch (kind)
			{
				case "sideWipedOut": return StudioText.Get("encounters.rule.kind.wiped");
				case "defeat": return StudioText.Get("encounters.rule.kind.defeat");
				case "surviveRounds": return StudioText.Get("encounters.rule.kind.survive");
				case "reach": return StudioText.Get("encounters.rule.kind.reach");
				case "roundLimit": return StudioText.Get("encounters.rule.kind.limit");
				case "protect": return StudioText.Get("encounters.rule.kind.protect");
				default: return StudioText.Get("encounters.rule.kind.hook");
			}
		}

		/// <summary>An event (Events) as the screen offers to add a handler for it, in words.</summary>
		public static string EventAddName(string on)
		{
			switch (on)
			{
				case EncounterEventHandler.FightStart: return StudioText.Get("encounters.event.add.fight_start");
				case EncounterEventHandler.RoundStart: return StudioText.Get("encounters.event.add.round_start");
				case EncounterEventHandler.RoundEnd: return StudioText.Get("encounters.event.add.round_end");
				case EncounterEventHandler.TurnStart: return StudioText.Get("encounters.event.add.turn_start");
				case EncounterEventHandler.TurnEnd: return StudioText.Get("encounters.event.add.turn_end");
				case EncounterEventHandler.UnitDied: return StudioText.Get("encounters.event.add.died");
				case EncounterEventHandler.UnitSpawned: return StudioText.Get("encounters.event.add.spawned");
				case EncounterEventHandler.HealthBelow: return StudioText.Get("encounters.event.add.health");
				case EncounterEventHandler.Reached: return StudioText.Get("encounters.event.add.reached");
				case EncounterEventHandler.Won: return StudioText.Get("encounters.event.add.won");
				default: return StudioText.Get("encounters.event.add.lost");
			}
		}

		/// <summary>What an argument of a kind (EncounterSteps' kinds) is, in words, with its parameter's name.</summary>
		public static string ArgKindName(string kind, string name)
		{
			switch (kind)
			{
				case "role": return StudioText.Get("encounters.kind.role", ("name", name));
				case "position": return StudioText.Get("encounters.kind.position", ("name", name));
				case "number": return StudioText.Get("encounters.kind.number", ("name", name));
				case "text": return StudioText.Get("encounters.kind.text", ("name", name));
				case "flag": return StudioText.Get("encounters.kind.flag", ("name", name));
				case "choice": return StudioText.Get("encounters.kind.choice", ("name", name));
				case "steps": return StudioText.Get("encounters.kind.steps", ("name", name));
				default: return StudioText.Get("encounters.kind.value", ("name", name));
			}
		}

		/// <summary>What a scenery step does to its piece (show, hide, play, state), in words.</summary>
		public static string SceneryActionName(string action)
		{
			switch (action)
			{
				case "hide": return StudioText.Get("encounters.scenery.hide");
				case "play": return StudioText.Get("encounters.scenery.play");
				case "state": return StudioText.Get("encounters.scenery.state");
				default: return StudioText.Get("encounters.scenery.show");
			}
		}

		/// <summary>A side of the camera's box (left, bottom, right, top), in words.</summary>
		public static string BoxSideName(string side)
		{
			switch (side)
			{
				case "left": return StudioText.Get("encounters.camera.left");
				case "bottom": return StudioText.Get("encounters.camera.bottom");
				case "right": return StudioText.Get("encounters.camera.right");
				default: return StudioText.Get("encounters.camera.top");
			}
		}

		/// <summary>When a dialog node's steps play (onEnter, onChoose, onAfter), in words.</summary>
		public static string NodeMomentName(string moment)
		{
			switch (moment)
			{
				case "onEnter": return StudioText.Get("encounters.dialogs.on_enter");
				case "onChoose": return StudioText.Get("encounters.dialogs.on_choose");
				default: return StudioText.Get("encounters.dialogs.on_after");
			}
		}

		/// <summary>A text field of an object, or null (read without making it).</summary>
		public static string Text(JSONNode node, string key)
		{
			return node != null && node.IsObject && node.HasKey(key) && node[key].IsString ? node[key].Value : null;
		}

		/// <summary>A number field of an object, or null.</summary>
		public static double? Number(JSONNode node, string key)
		{
			return node != null && node.IsObject && node.HasKey(key) && node[key].IsNumber ? node[key].AsDouble : (double?)null;
		}

		/// <summary>A true/false field of an object (false when it has none).</summary>
		public static bool Flag(JSONNode node, string key)
		{
			return node != null && node.IsObject && node.HasKey(key) && node[key].IsBoolean && node[key].AsBool;
		}

		/// <summary>A number as the screen says it (up to two decimals).</summary>
		public static string Shown(double value)
		{
			return value.ToString("0.##", CultureInfo.InvariantCulture);
		}

		/// <summary>Whether an item of spawns is a group of spawns ({"group", "weight", "spawns"}).</summary>
		public static bool IsGroup(JSONNode item)
		{
			return item != null && item.IsObject && item.HasKey("spawns") && item["spawns"].IsArray;
		}

		/// <summary>A new spawn: a unit at a named position or a point, an enemy the AI plays.</summary>
		public static JSONObject Spawn(string unit, JSONNode position)
		{
			JSONObject spawn = new JSONObject();
			spawn["unit"] = unit ?? "";
			spawn["position"] = position == null ? (JSONNode)"" : position.Clone();
			return spawn;
		}

		/// <summary>A point of the room as a spawn's position writes it ([x, y], two decimals).</summary>
		public static JSONArray Point(float x, float y)
		{
			JSONArray point = new JSONArray();
			point.Add(Math.Round(x, 2));
			point.Add(Math.Round(y, 2));
			return point;
		}

		/// <summary>A spawn's position in words: a named position, or a point ("at 3.3, -1.8"), or none.</summary>
		public static string Where(JSONNode position)
		{
			if (position == null)
			{
				return StudioText.Get("encounters.spawn.nowhere");
			}
			if (position.IsString)
			{
				return position.Value.Length == 0 ? StudioText.Get("encounters.spawn.nowhere") : StudioText.Get("encounters.spawn.at_named", ("position", position.Value));
			}
			if (position.IsArray && position.Count == 2)
			{
				return StudioText.Get("encounters.spawn.at_point", ("x", Shown(position[0].AsDouble)), ("y", Shown(position[1].AsDouble)));
			}
			return StudioText.Get("encounters.spawn.at_other", ("position", position.ToString()));
		}

		/// <summary>When a spawn arrives (Arrivals): decorative, held, a round past the first, else at the start.</summary>
		public static string ArrivalOf(JSONNode spawn)
		{
			if (Flag(spawn, "decorative"))
			{
				return "decorative";
			}
			if (Flag(spawn, "held"))
			{
				return "held";
			}
			double? round = Number(spawn, "round");
			return round.HasValue && round.Value > 1 ? "round" : "start";
		}

		/// <summary>A spawn changed to arrive so (its round, held and decorative set as the game reads them; a wave in round 2 unless it had one).</summary>
		public static JSONObject WithArrival(JSONNode spawn, string arrival)
		{
			JSONObject copy = (JSONObject)spawn.Clone();
			double round = Number(spawn, "round") ?? 2;
			copy.Remove("round");
			copy.Remove("held");
			copy.Remove("decorative");
			switch (arrival)
			{
				case "round":
					copy["round"] = Math.Max(2, (int)round);
					break;
				case "held":
					copy["held"] = true;
					break;
				case "decorative":
					copy["decorative"] = true;
					copy.Remove("side");
					copy.Remove("control");
					break;
			}
			return copy;
		}

		/// <summary>A spawn with a field set (null or the game's default takes it out).</summary>
		public static JSONObject With(JSONNode item, string key, JSONNode value)
		{
			JSONObject copy = (JSONObject)item.Clone();
			if (value == null || value.IsString && value.Value.Length == 0)
			{
				copy.Remove(key);
			}
			else
			{
				copy[key] = value.Clone();
			}
			return copy;
		}

		/// <summary>A side in words.</summary>
		public static string SideName(string side)
		{
			switch (side)
			{
				case "GoodSide": return StudioText.Get("encounters.side.good");
				case "OwnSide": return StudioText.Get("encounters.side.own");
				default: return StudioText.Get("encounters.side.bad");
			}
		}

		/// <summary>Who plays a spawn in words.</summary>
		public static string ControlName(string control)
		{
			switch (control)
			{
				case "Player": return StudioText.Get("encounters.control.player");
				case "Passive": return StudioText.Get("encounters.control.passive");
				default: return StudioText.Get("encounters.control.ai");
			}
		}

		/// <summary>When a spawn arrives, in words.</summary>
		public static string ArrivalName(string arrival, JSONNode spawn = null)
		{
			switch (arrival)
			{
				case "round": return StudioText.Get("encounters.arrival.round", ("round", (int)(Number(spawn, "round") ?? 2)));
				case "held": return StudioText.Get("encounters.arrival.held");
				case "decorative": return StudioText.Get("encounters.arrival.decorative");
				default: return StudioText.Get("encounters.arrival.start");
			}
		}

		/// <summary>A spawn in words: its unit (named as the content names it), where, on which side and who plays it, its name for steps, and when it arrives.</summary>
		public static string SpawnWords(JSONNode spawn, Func<string, string> unitName)
		{
			string unit = Text(spawn, "unit") ?? "";
			string name = unit.Length == 0 ? StudioText.Get("encounters.spawn.no_unit") : unitName?.Invoke(unit) ?? unit;
			List<string> parts = new List<string> { StudioText.Get("encounters.spawn.who", ("unit", name), ("where", Where(spawn != null && spawn.HasKey("position") ? spawn["position"] : null))) };
			string arrival = ArrivalOf(spawn);
			if (arrival != "decorative")
			{
				parts.Add(SideName(Text(spawn, "side")));
				parts.Add(ControlName(Text(spawn, "control")));
			}
			string role = Text(spawn, "role");
			if (!string.IsNullOrEmpty(role))
			{
				parts.Add(StudioText.Get("encounters.spawn.called", ("role", role)));
			}
			parts.Add(ArrivalName(arrival, spawn));
			if (spawn != null && spawn.HasKey("loadout"))
			{
				parts.Add(StudioText.Get("encounters.spawn.kit_changed"));
			}
			return string.Join(" · ", parts);
		}

		/// <summary>A new rule of a kind (RuleKinds), the role or position given where it needs one.</summary>
		public static JSONNode Rule(string kind, string role = null, string position = null)
		{
			JSONObject rule = new JSONObject();
			switch (kind)
			{
				case "sideWipedOut":
					return new JSONString("sideWipedOut");
				case "surviveRounds":
					rule["surviveRounds"] = 5;
					return rule;
				case "roundLimit":
					rule["roundLimit"] = 8;
					return rule;
				case "defeat":
					rule["defeat"] = role ?? "boss";
					return rule;
				case "protect":
					rule["protect"] = role ?? "party.legend";
					return rule;
				case "reach":
					JSONObject reach = new JSONObject();
					reach["role"] = role ?? "party";
					reach["position"] = position ?? "";
					rule["reach"] = reach;
					return rule;
				case "hook":
					rule["hook"] = "MyFight.Ends";
					return rule;
				default:
					return null;
			}
		}

		/// <summary>The kind of a rule (RuleKinds), or null for one the screen doesn't know.</summary>
		public static string RuleKind(JSONNode rule)
		{
			if (rule == null)
			{
				return null;
			}
			if (rule.IsString)
			{
				return rule.Value == "sideWipedOut" ? "sideWipedOut" : null;
			}
			return rule.IsObject ? RuleKinds.FirstOrDefault(rule.HasKey) : null;
		}

		/// <summary>Whether a rule ends the fight as the party's win (else its loss; the game's own rule does both).</summary>
		public static bool Wins(string kind)
		{
			return kind == "defeat" || kind == "surviveRounds" || kind == "reach";
		}

		/// <summary>A rule in words.</summary>
		public static string RuleWords(JSONNode rule)
		{
			switch (RuleKind(rule))
			{
				case "sideWipedOut": return StudioText.Get("encounters.rule.wiped");
				case "surviveRounds": return StudioText.Get("encounters.rule.survive", ("rounds", (int)(Number(rule, "surviveRounds") ?? 0)));
				case "roundLimit": return StudioText.Get("encounters.rule.limit", ("rounds", (int)(Number(rule, "roundLimit") ?? 0)));
				case "defeat": return StudioText.Get("encounters.rule.defeat", ("role", Text(rule, "defeat") ?? ""));
				case "protect": return StudioText.Get("encounters.rule.protect", ("role", Text(rule, "protect") ?? ""));
				case "reach": return StudioText.Get("encounters.rule.reach", ("role", Text(rule["reach"], "role") ?? ""), ("position", Text(rule["reach"], "position") ?? ""));
				case "hook": return StudioText.Get("encounters.rule.hook", ("hook", Text(rule, "hook") ?? ""));
				default: return StudioText.Get("encounters.rule.other", ("rule", rule == null ? "" : rule.ToString()));
			}
		}

		/// <summary>A rule in words as a sentence: capitalised, but for one that starts with the role it names as typed (chief is beaten.), which keeps its name.</summary>
		public static string RuleSentence(JSONNode rule, string words)
		{
			string kind = RuleKind(rule);
			string role = kind == "defeat" ? Text(rule, "defeat") : kind == "protect" ? Text(rule, "protect") : kind == "reach" ? Text(rule["reach"], "role") : null;
			return !string.IsNullOrEmpty(role) && (words ?? "").StartsWith(role, StringComparison.Ordinal) ? StudioText.Ended(words) : StudioText.Sentence(words);
		}

		/// <summary>A new event handler for an event (Events), once, with no steps yet (a round's round 1, a unit's role the one given).</summary>
		public static JSONObject Handler(string on, string role = null)
		{
			JSONObject handler = new JSONObject();
			handler["on"] = on;
			switch (on)
			{
				case EncounterEventHandler.RoundStart:
				case EncounterEventHandler.RoundEnd:
					handler["round"] = 1;
					break;
				case EncounterEventHandler.HealthBelow:
					handler["role"] = role ?? "boss";
					handler["fraction"] = 0.5;
					break;
				case EncounterEventHandler.Reached:
					handler["role"] = role ?? "party";
					handler["position"] = "";
					break;
				case EncounterEventHandler.TurnStart:
				case EncounterEventHandler.TurnEnd:
				case EncounterEventHandler.UnitDied:
				case EncounterEventHandler.UnitSpawned:
					if (!string.IsNullOrEmpty(role))
					{
						handler["role"] = role;
					}
					break;
			}
			handler["once"] = true;
			handler["steps"] = new JSONArray();
			return handler;
		}

		/// <summary>When a handler plays, in words ("When round 3 starts", "When boss drops below half (once)").</summary>
		public static string HandlerWords(JSONNode handler)
		{
			string on = Text(handler, "on") ?? "";
			string role = Text(handler, "role");
			string who = string.IsNullOrEmpty(role) ? StudioText.Get("encounters.event.anyone") : role;
			double? round = Number(handler, "round");
			string words;
			switch (on)
			{
				case EncounterEventHandler.FightStart: words = StudioText.Get("encounters.event.fight_start"); break;
				case EncounterEventHandler.Won: words = StudioText.Get("encounters.event.won"); break;
				case EncounterEventHandler.Lost: words = StudioText.Get("encounters.event.lost"); break;
				case EncounterEventHandler.RoundStart: words = round.HasValue ? StudioText.Get("encounters.event.round_start", ("round", (int)round.Value)) : StudioText.Get("encounters.event.every_round_start"); break;
				case EncounterEventHandler.RoundEnd: words = round.HasValue ? StudioText.Get("encounters.event.round_end", ("round", (int)round.Value)) : StudioText.Get("encounters.event.every_round_end"); break;
				case EncounterEventHandler.TurnStart: words = StudioText.Get("encounters.event.turn_start", ("who", who)); break;
				case EncounterEventHandler.TurnEnd: words = StudioText.Get("encounters.event.turn_end", ("who", who)); break;
				case EncounterEventHandler.UnitDied: words = StudioText.Get("encounters.event.died", ("who", who)); break;
				case EncounterEventHandler.UnitSpawned: words = StudioText.Get("encounters.event.spawned", ("who", who)); break;
				case EncounterEventHandler.HealthBelow: words = StudioText.Get("encounters.event.health", ("who", who), ("part", Part(Number(handler, "fraction") ?? 0.5))); break;
				case EncounterEventHandler.Reached: words = StudioText.Get("encounters.event.reached", ("who", who), ("position", Text(handler, "position") ?? "")); break;
				default: words = StudioText.Get("encounters.event.mod", ("on", on)); break;
			}
			return Flag(handler, "once") ? StudioText.Get("encounters.event.once", ("when", words)) : words;
		}

		/// <summary>A share of health in words ("half", "a quarter", "30%").</summary>
		public static string Part(double fraction)
		{
			if (Math.Abs(fraction - 0.5) < 1e-6)
			{
				return StudioText.Get("encounters.part.half");
			}
			if (Math.Abs(fraction - 0.25) < 1e-6)
			{
				return StudioText.Get("encounters.part.quarter");
			}
			return StudioText.Get("encounters.part.percent", ("percent", Math.Round(fraction * 100)));
		}

		/// <summary>When a cinematic of the script plays, in words (OnStart the opening, OnEnd when won, OnLose when lost, OnEndTurn n at a round's end, another by its name when a step or ability plays it).</summary>
		public static string CinematicWords(string name)
		{
			switch (name)
			{
				case "OnStart": return StudioText.Get("encounters.cinematic.start");
				case "OnEnd": return StudioText.Get("encounters.cinematic.end");
				case "OnLose": return StudioText.Get("encounters.cinematic.lose");
			}
			if (name != null && name.StartsWith("OnEndTurn", StringComparison.Ordinal) && int.TryParse(name.Substring("OnEndTurn".Length), out int round))
			{
				return StudioText.Get("encounters.cinematic.end_turn", ("round", round));
			}
			return StudioText.Get("encounters.cinematic.named", ("name", name ?? ""));
		}

		/// <summary>An enemy group (a sleeping camp) in words: its name, how many units, its wake range and area.</summary>
		public static string GroupWords(JSONNode group, int index, double wakeRange)
		{
			string name = Text(group, "group") ?? StudioText.Get("encounters.group.unnamed", ("n", index + 1));
			int units = group != null && group.HasKey("spawns") && group["spawns"].IsArray ? group["spawns"].Count : 0;
			int area = group != null && group.HasKey("area") && group["area"].IsArray ? group["area"].Count : 0;
			return StudioText.Plural("encounters.group.words", units, ("name", name), ("range", Shown(wakeRange)), ("area", area));
		}

		/// <summary>The encounter's wake range (its "wakeRange", else the game's 4).</summary>
		public static double WakeRange(JSONNode encounter)
		{
			return Number(encounter, "wakeRange") ?? 4;
		}

		/// <summary>The music a fight starts with, in words: none, a track, or the game's own (its init's prefab's, else the forest's).</summary>
		public static string MusicWords(JSONNode encounter)
		{
			string music = Text(encounter, Ironhide.Legends.Model.Content.Encounters.EncounterMusic.Field);
			if (music == null)
			{
				return StudioText.Get("encounters.music.default");
			}
			return music == Ironhide.Legends.Model.Content.Encounters.EncounterMusic.None ? StudioText.Get("encounters.music.none") : StudioText.Get("encounters.music.track", ("track", music));
		}

		/// <summary>The camera's box [minX, minY, maxX, maxY] of an encounter, or null.</summary>
		public static double[] Bounds(JSONNode encounter)
		{
			JSONNode camera = encounter != null && encounter.IsObject && encounter.HasKey("camera") ? encounter["camera"] : null;
			JSONNode bounds = camera != null && camera.IsObject && camera.HasKey("bounds") ? camera["bounds"] : null;
			return bounds != null && bounds.IsArray && bounds.Count == 4 ? bounds.Children.Select(b => b.AsDouble).ToArray() : null;
		}

		/// <summary>The camera in words: its box, a locked zoom, a zoom range, or the game's own.</summary>
		public static string CameraWords(JSONNode encounter)
		{
			JSONNode camera = encounter != null && encounter.IsObject && encounter.HasKey("camera") ? encounter["camera"] : null;
			if (camera == null || !camera.IsObject)
			{
				return StudioText.Get("encounters.camera.default");
			}
			List<string> parts = new List<string>();
			double[] bounds = Bounds(encounter);
			if (bounds != null)
			{
				parts.Add(StudioText.Get("encounters.camera.box", ("left", Shown(bounds[0])), ("bottom", Shown(bounds[1])), ("right", Shown(bounds[2])), ("top", Shown(bounds[3]))));
			}
			double? zoom = Number(camera, "zoom");
			if (zoom.HasValue)
			{
				parts.Add(StudioText.Get("encounters.camera.locked", ("zoom", Shown(zoom.Value))));
			}
			if (camera.HasKey("zooms") && camera["zooms"].IsArray && camera["zooms"].Count == 2)
			{
				parts.Add(StudioText.Get("encounters.camera.range", ("near", Shown(camera["zooms"][0].AsDouble)), ("wide", Shown(camera["zooms"][1].AsDouble))));
			}
			return parts.Count == 0 ? StudioText.Get("encounters.camera.default") : string.Join(" · ", parts);
		}
	}
}
