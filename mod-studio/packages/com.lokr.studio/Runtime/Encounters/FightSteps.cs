using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content.Encounters;

namespace Lokr.Studio.Encounters
{
	/// <summary>A step kind the encounter screen offers to add: its id, the words it is offered by and the step it makes.</summary>
	public sealed class FightStepKind
	{
		public string Id;

		public string Method;

		public Func<FightStepMaking, JSONNode> Make;

		/// <summary>Its name in words.</summary>
		public string Name()
		{
			return FightWords.StepKindName(Id);
		}
	}

	/// <summary>What a new step is made from: the draft (for new lines' numbers) and the roles, positions, dialogs and groups the fight has.</summary>
	public sealed class FightStepMaking
	{
		public EncounterDraft Draft;

		public string Role;

		public string Position;

		public string Dialog;

		public string Group;

		public string Piece;

		/// <summary>A piece or picture a step can spawn (the mod's first spawnable piece), or null.</summary>
		public string Spawnable;
	}

	/// <summary>Encounter steps ({"Method": args}, the game's encounter-json.md "Steps and values") in a modder's words: each step said as a sentence (the common ones by their meaning, the rest by the game's method and arguments), the steps they hold (Sequence, Parallel, the steps arguments of any call), their arguments bound as the game binds them (CinematicJson.Resolve) and each argument's kind from the game's list (EncounterSteps), so an editor can give every argument a typed field and write it back as the game reads it; the kinds the screen offers to add; what is wrong with one is the game's own words (EncounterSteps.Problem).</summary>
	public static class FightSteps
	{
		private static List<EncounterSteps.Call> all;

		/// <summary>The kinds offered to add, in order.</summary>
		public static readonly List<FightStepKind> Kinds = new List<FightStepKind>
		{
			new FightStepKind { Id = "say", Method = "ShowComment", Make = m => Call("ShowComment", new JSONString(m.Role ?? Ironhide.Legends.Model.Game.Fight.FightRoles.PartyLegend), m.Draft.NewLine("C", StudioText.Get("encounters.step.new_line")), 1.8) },
			new FightStepKind { Id = "move", Method = "MoveCinematicUnit", Make = m => Call("MoveCinematicUnit", new JSONString(m.Role ?? Ironhide.Legends.Model.Game.Fight.FightRoles.PartyLegend), new JSONString(m.Position ?? ""), false) },
			new FightStepKind { Id = "camera", Method = "CameraFollowGroup", Make = m => One("CameraFollowGroup", "GoodSide") },
			new FightStepKind { Id = "shake", Method = "ShakeCamera", Make = m => One("ShakeCamera", 0.5) },
			new FightStepKind { Id = "effect", Method = "AddFxToPosition", Make = m => Call("AddFxToPosition", new JSONString(""), One("FindCinematicPos", m.Position ?? "")) },
			new FightStepKind { Id = "music", Method = "PlayMusic", Make = m => One("PlayMusic", "") },
			new FightStepKind { Id = "wait", Method = "Sleep", Make = m => One("Sleep", 1.0) },
			new FightStepKind { Id = "dialog", Method = "ShowDialog", Make = m => One("ShowDialog", m.Dialog ?? "") },
			new FightStepKind { Id = "bring", Method = "SpawnUnits", Make = m => One("SpawnUnits", m.Role ?? "") },
			new FightStepKind { Id = "wake", Method = "WakeGroup", Make = m => One("WakeGroup", m.Group ?? "") },
			new FightStepKind { Id = "scenery", Method = "Scenery", Make = m => Call("Scenery", new JSONString(m.Piece ?? ""), new JSONString("show")) },
			new FightStepKind { Id = "piece", Method = "SpawnPiece", Make = m => Call("SpawnPiece", new JSONString(m.Spawnable ?? ""), new JSONString(m.Position ?? "")) },
			new FightStepKind { Id = "sound", Method = "PlaySound", Make = m => One("PlaySound", "") },
			new FightStepKind { Id = "win", Method = "WinFight", Make = m => Call("WinFight") },
			new FightStepKind { Id = "lose", Method = "LoseFight", Make = m => Call("LoseFight") },
			new FightStepKind { Id = "in_order", Method = "Sequence", Make = m => One("Sequence", new JSONArray()) },
			new FightStepKind { Id = "together", Method = "Parallel", Make = m => One("Parallel", new JSONArray()) },
			new FightStepKind { Id = "csharp", Method = "hook", Make = m => One("hook", "MyFight.Step") }
		};

		/// <summary>The kind offered by its id, or null.</summary>
		public static FightStepKind Kind(string id)
		{
			return Kinds.FirstOrDefault(k => k.Id == id);
		}

		/// <summary>Every step the game can play (EncounterSteps.All), read once.</summary>
		public static List<EncounterSteps.Call> All => all ?? (all = EncounterSteps.All());

		/// <summary>A call {"Method": args} of these arguments (none: [], one: the value itself, else a list).</summary>
		public static JSONObject Call(string method, params JSONNode[] args)
		{
			JSONObject step = new JSONObject();
			if (args == null || args.Length == 0)
			{
				step[method] = new JSONArray();
			}
			else if (args.Length == 1)
			{
				step[method] = args[0];
			}
			else
			{
				JSONArray list = new JSONArray();
				foreach (JSONNode arg in args)
				{
					list.Add(arg ?? JSONNull.CreateOrGet());
				}
				step[method] = list;
			}
			return step;
		}

		/// <summary>A call of one argument.</summary>
		public static JSONObject One(string method, JSONNode arg)
		{
			JSONObject step = new JSONObject();
			step[method] = arg;
			return step;
		}

		/// <summary>The method a step calls (its one key; "hook" for a C# step), or null when it isn't a call.</summary>
		public static string Method(JSONNode step)
		{
			if (step == null || !step.IsObject)
			{
				return null;
			}
			if (step.HasKey("hook"))
			{
				return "hook";
			}
			List<string> keys = step.Linq.Select(p => p.Key).Where(k => k != "$comment").ToList();
			return keys.Count == 1 ? keys[0] : null;
		}

		/// <summary>A step's call as the game binds it: its method's description (EncounterSteps) and its arguments' nodes, or null when the game can't bind it.</summary>
		public static (EncounterSteps.Call call, List<JSONNode> args)? Bound(JSONNode step)
		{
			string method = Method(step);
			if (method == null || method == "hook" || method == "Instant" || method == "Wrap" || method == "WaitUntil")
			{
				return null;
			}
			try
			{
				(MethodInfo found, List<JSONNode> args) = CinematicJson.Resolve(method, step[method]);
				EncounterSteps.Call call = EncounterSteps.Named(method).FirstOrDefault(c => c.method == found) ?? EncounterSteps.Named(found.Name).FirstOrDefault(c => c.method == found);
				return call == null ? ((EncounterSteps.Call, List<JSONNode>)?)null : (call, args);
			}
			catch (FormatException)
			{
				return null;
			}
		}

		/// <summary>A step with one argument changed (the rest kept), written back as the game reads it.</summary>
		public static JSONObject WithArg(JSONNode step, int index, JSONNode value)
		{
			(EncounterSteps.Call call, List<JSONNode> args)? bound = Bound(step);
			if (bound == null)
			{
				return (JSONObject)step.Clone();
			}
			List<JSONNode> args = bound.Value.args.Select(a => a.Clone()).ToList();
			while (args.Count <= index)
			{
				args.Add(JSONNull.CreateOrGet());
			}
			args[index] = value ?? JSONNull.CreateOrGet();
			return Written(Method(step), bound.Value.call, args);
		}

		/// <summary>A call of a method (an overload's description) written as the game reads it: none as [], a single argument as itself (in a list when it is a list for a method not taking one), else a list, trailing nulls left out.</summary>
		public static JSONObject Written(string method, EncounterSteps.Call call, List<JSONNode> args)
		{
			List<JSONNode> values = args.ToList();
			while (values.Count > 0 && (values[values.Count - 1] == null || values[values.Count - 1].IsNull) && values.Count > 1)
			{
				values.RemoveAt(values.Count - 1);
			}
			JSONObject step = new JSONObject();
			if (values.Count == 0 || call.parameters.Count == 0)
			{
				step[method] = new JSONArray();
			}
			else if (values.Count == 1 && call.parameters.Count == 1)
			{
				JSONNode only = values[0];
				if (only.IsArray && !call.parameters[0].list)
				{
					JSONArray wrapped = new JSONArray();
					wrapped.Add(only);
					step[method] = wrapped;
				}
				else
				{
					step[method] = only;
				}
			}
			else
			{
				JSONArray list = new JSONArray();
				foreach (JSONNode value in values)
				{
					list.Add(value);
				}
				step[method] = list;
			}
			return step;
		}

		/// <summary>A new step of any of the game's methods, its arguments empty as their kinds start (a role or text "", a number 1, a flag false, a choice its first, steps []).</summary>
		public static JSONObject Blank(EncounterSteps.Call call)
		{
			List<JSONNode> args = call.parameters.Select(p => BlankOf(p)).ToList();
			return Written(call.name, call, args);
		}

		private static JSONNode BlankOf(EncounterSteps.Parameter parameter)
		{
			switch (parameter.kind)
			{
				case EncounterSteps.Number: return new JSONNumber(1);
				case EncounterSteps.Flag: return new JSONBool(false);
				case EncounterSteps.Choice: return new JSONString(parameter.choices.FirstOrDefault() ?? "");
				case EncounterSteps.Steps: return new JSONArray();
				case EncounterSteps.Value: return parameter.list ? (JSONNode)new JSONArray() : JSONNull.CreateOrGet();
				default: return parameter.list ? (JSONNode)new JSONArray() : new JSONString("");
			}
		}

		/// <summary>Where a step holds steps of its own: (the path part under the step, the list's node) for Sequence and Parallel (the list itself), Instant's calls, and every argument of the steps kind (a list, or one step).</summary>
		public static List<(List<object> parts, JSONNode node)> Holds(JSONNode step)
		{
			List<(List<object>, JSONNode)> held = new List<(List<object>, JSONNode)>();
			string method = Method(step);
			if (method == null || method == "hook")
			{
				return held;
			}
			JSONNode value = step[method];
			if (method == "Wrap")
			{
				held.Add((new List<object> { method }, value));
				return held;
			}
			if (method == "Instant" || method == "WaitUntil")
			{
				return held;
			}
			(EncounterSteps.Call call, List<JSONNode> args)? bound = Bound(step);
			if (bound == null)
			{
				return held;
			}
			for (int i = 0; i < bound.Value.call.parameters.Count && i < bound.Value.args.Count; i++)
			{
				if (bound.Value.call.parameters[i].kind != EncounterSteps.Steps)
				{
					continue;
				}
				List<object> parts = bound.Value.call.parameters.Count == 1 && !(value.IsArray && !bound.Value.call.parameters[0].list) ? new List<object> { method } : new List<object> { method, i };
				held.Add((parts, bound.Value.args[i]));
			}
			return held;
		}

		/// <summary>Whether a step holds steps of its own (in order, together, a condition's).</summary>
		public static bool IsGroup(JSONNode step)
		{
			return Holds(step).Count > 0;
		}

		/// <summary>What is wrong with a step in the game's words (EncounterSteps.Problem), or null when it would build.</summary>
		public static string Problem(JSONNode step)
		{
			try
			{
				return EncounterSteps.Problem(step);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				return exception.Message;
			}
		}

		/// <summary>A step in words, as a sentence without its full stop (the draft reads its lines in a language; null: English).</summary>
		public static string Words(JSONNode step, EncounterDraft draft = null, string language = null)
		{
			string method = Method(step);
			if (method == null)
			{
				return StudioText.Get("encounters.step.unread", ("json", step == null ? "" : step.ToString()));
			}
			if (method == "hook")
			{
				return StudioText.Get("encounters.step.csharp", ("hook", step["hook"].Value));
			}
			JSONNode value = step[method];
			if (method == "Instant")
			{
				return StudioText.Get("encounters.step.instant", ("what", StudioText.List(CinematicJson.Calls(value).Select(c => Words(c, draft, language)))));
			}
			if (method == "Wrap")
			{
				return StudioText.Get("encounters.step.wrap", ("what", Words(value, draft, language)));
			}
			if (method == "WaitUntil")
			{
				return StudioText.Get("encounters.step.wait_until", ("what", Value(value, draft, language)));
			}
			(EncounterSteps.Call call, List<JSONNode> args)? bound = Bound(step);
			List<JSONNode> args = bound?.args ?? (value.IsArray ? value.Children.ToList() : new List<JSONNode> { value });
			string A(int i) => i < args.Count ? Value(args[i], draft, language) : "";
			int Count(int i) => i < args.Count && args[i].IsArray ? args[i].Count : 0;
			switch (method)
			{
				case "ShowComment": return StudioText.Get("encounters.step.say", ("text", A(1)), ("who", A(0)), ("seconds", A(2)));
				case "MoveCinematicUnit": return args.Count > 2 && args[2].IsBoolean && args[2].AsBool ? StudioText.Get("encounters.step.run", ("who", A(0)), ("where", A(1))) : StudioText.Get("encounters.step.move", ("who", A(0)), ("where", A(1)));
				case "Sleep": return StudioText.Get("encounters.step.wait", ("seconds", A(0)));
				case "Sequence": return StudioText.Plural("encounters.step.in_order", Count(0));
				case "Parallel": return StudioText.Plural("encounters.step.together", Count(0));
				case "CameraFollowGroup": return StudioText.Get("encounters.step.camera_follows", ("who", SideWords(A(0))));
				case "CameraLooksAtGroup": return StudioText.Get("encounters.step.camera_looks", ("who", SideWords(A(0))));
				case "CameraLooksAtAllUnits": return StudioText.Get("encounters.step.camera_all");
				case "CameraLooksAtPositions": return StudioText.Get("encounters.step.camera_places", ("where", A(0)));
				case "CameraStartsAtPosition": return StudioText.Get("encounters.step.camera_starts", ("where", A(0)));
				case "ShakeCamera":
				case "ShakeCameraInstant": return StudioText.Get("encounters.step.shake", ("seconds", A(0)));
				case "AddFxToPosition": return StudioText.Get("encounters.step.effect_at", ("effect", A(0)), ("where", A(1)));
				case "AddFxToUnit": return StudioText.Get("encounters.step.effect_on", ("effect", A(0)), ("who", A(1)));
				case "PlayMusic": return StudioText.Get("encounters.step.music", ("track", A(0)));
				case "StopPlayListMusic": return StudioText.Get("encounters.step.music_stop");
				case "PlaySound": return StudioText.Get("encounters.step.sound", ("sound", A(0)));
				case "PlayUnitSound": return StudioText.Get("encounters.step.unit_sound", ("who", A(0)), ("sound", A(1)));
				case "ShowDialog": return StudioText.Get("encounters.step.dialog", ("dialog", A(0)));
				case "SpawnUnits": return StudioText.Get("encounters.step.bring", ("role", A(0)));
				case "WakeGroup": return StudioText.Get("encounters.step.wake", ("group", A(0)));
				case "Scenery": return SceneryWords(A(0), args.Count > 1 ? args[1].Value : "", A(2));
				case "SpawnPiece": return StudioText.Get("encounters.step.piece", ("piece", A(0)), ("where", A(1)));
				case "WinFight": return StudioText.Get("encounters.step.win");
				case "LoseFight": return StudioText.Get("encounters.step.lose");
				case "KillUnits": return StudioText.Get("encounters.step.kill", ("role", A(0)));
				case "ReviveUnits": return StudioText.Get("encounters.step.revive", ("role", A(0)));
				case "RefillUnits": return StudioText.Get("encounters.step.refill", ("role", A(0)));
				case "RemoveUnits": return StudioText.Get("encounters.step.remove", ("role", A(0)));
				case "GiveTurn": return StudioText.Get("encounters.step.give_turn", ("role", A(0)));
				case "SkipTurn": return StudioText.Get("encounters.step.skip_turn");
				case "EndRound": return StudioText.Get("encounters.step.end_round");
				case "StartFight": return StudioText.Get("encounters.step.start_fight");
				case "SetCurtain": return args.Count > 0 && args[0].IsBoolean && args[0].AsBool ? StudioText.Get("encounters.step.curtain_up") : StudioText.Get("encounters.step.curtain_down");
				case "SetCinematicBarsVisibility": return args.Count > 0 && args[0].IsBoolean && args[0].AsBool ? StudioText.Get("encounters.step.bars_on") : StudioText.Get("encounters.step.bars_off");
				case "FromCinematicToUnit": return StudioText.Get("encounters.step.joins", ("role", A(0)), ("side", SideWords(A(1))));
				case "PlayInstantAnimation": return StudioText.Get("encounters.step.animation", ("who", A(0)), ("animation", A(1)));
			}
			string shown = method.StartsWith(CinematicJson.AbilitiesPrefix, StringComparison.Ordinal) ? method.Substring(CinematicJson.AbilitiesPrefix.Length) : method;
			return args.Count == 0 || args.All(a => a == null || a.IsNull) ? StudioText.Get("encounters.step.other_none", ("method", EncounterWords.Spaced(shown))) : StudioText.Get("encounters.step.other", ("method", EncounterWords.Spaced(shown)), ("args", StudioText.List(args.Where(a => a != null && !a.IsNull).Select(a => Value(a, draft, language)))));
		}

		/// <summary>A scenery step in words (its piece shown, hidden, played again or switched to a look).</summary>
		public static string SceneryWords(string piece, string action, string state)
		{
			switch (action)
			{
				case "hide": return StudioText.Get("encounters.step.scenery_hide", ("piece", piece));
				case "play": return StudioText.Get("encounters.step.scenery_play", ("piece", piece));
				case "state": return StudioText.Get("encounters.step.scenery_state", ("piece", piece), ("state", state));
				default: return StudioText.Get("encounters.step.scenery_show", ("piece", piece));
			}
		}

		/// <summary>A value in words: a line's text in quotes, a unit or position call by its name, a point, a number, yes or no, a list of values, a call by its method.</summary>
		public static string Value(JSONNode value, EncounterDraft draft = null, string language = null)
		{
			if (value == null || value.IsNull)
			{
				return StudioText.Get("encounters.value.none");
			}
			if (value.IsString)
			{
				return value.Value.Length == 0 ? StudioText.Get("encounters.value.empty") : RoleWords(value.Value);
			}
			if (value.IsNumber)
			{
				return FightWords.Shown(value.AsDouble);
			}
			if (value.IsBoolean)
			{
				return value.AsBool ? StudioText.Get("encounters.value.yes") : StudioText.Get("encounters.value.no");
			}
			if (value.IsArray)
			{
				if (value.Count == 2 && value[0].IsNumber && value[1].IsNumber)
				{
					return StudioText.Get("encounters.value.point", ("x", FightWords.Shown(value[0].AsDouble)), ("y", FightWords.Shown(value[1].AsDouble)));
				}
				return StudioText.List(value.Children.Select(v => Value(v, draft, language)));
			}
			if (value.IsObject && value.HasKey("loc"))
			{
				string text = draft?.Line(value, language) ?? (value.HasKey("en") ? value["en"].Value : "");
				return StudioText.Get("encounters.value.line", ("text", text ?? ""));
			}
			if (value.IsObject && value.HasKey("hook"))
			{
				return StudioText.Get("encounters.value.hook", ("hook", value["hook"].Value));
			}
			string method = Method(value);
			if (method == null)
			{
				return value.ToString();
			}
			JSONNode args = value[method];
			switch (method)
			{
				case "FindCinematicUnit":
				case "FindCinematicUnitOptional":
				case "FindCinematicPos":
					return Value(args, draft, language);
				case "RoomPosition":
					return Value(args, draft, language);
			}
			return StudioText.Get("encounters.value.call", ("method", EncounterWords.Spaced(method)), ("args", args.IsArray && args.Count == 0 ? "" : Value(args, draft, language)));
		}

		/// <summary>A role of the fight's own (FightRoles) in words (the party, the legend, party member n), any other name as it is.</summary>
		public static string RoleWords(string role)
		{
			if (role == Ironhide.Legends.Model.Game.Fight.FightRoles.Party)
			{
				return StudioText.Get("encounters.value.party");
			}
			if (role == Ironhide.Legends.Model.Game.Fight.FightRoles.PartyLegend)
			{
				return StudioText.Get("encounters.value.legend");
			}
			if (role != null && role.StartsWith(Ironhide.Legends.Model.Game.Fight.FightRoles.Party + ".", StringComparison.Ordinal) && int.TryParse(role.Substring(Ironhide.Legends.Model.Game.Fight.FightRoles.Party.Length + 1), out int seat))
			{
				return StudioText.Get("encounters.value.seat", ("seat", seat));
			}
			return role;
		}

		/// <summary>A side's name as a step says it (the party, the enemies, the others).</summary>
		public static string SideWords(string side)
		{
			switch (side)
			{
				case "GoodSide": return StudioText.Get("encounters.value.party");
				case "BadSide": return StudioText.Get("encounters.value.enemies");
				default: return side;
			}
		}

		/// <summary>A line's English text, or a plain text's, or null.</summary>
		public static string English(JSONNode value)
		{
			return value == null ? null : value.IsString ? value.Value : value.IsObject && value.HasKey("en") ? value["en"].Value : null;
		}

		/// <summary>A number argument's value, or null when it isn't a number.</summary>
		public static double? NumberOf(JSONNode value)
		{
			return value != null && value.IsNumber ? value.AsDouble : (double?)null;
		}

		/// <summary>A position argument as it should be written for a parameter: a name for a text one (posId), else a call finding it ({"FindCinematicPos": name}); a point as {"RoomPosition": [x, y]} for a position value, itself for an object one.</summary>
		public static JSONNode PositionFor(EncounterSteps.Parameter parameter, string name, JSONArray point = null)
		{
			bool plain = parameter.type == "String" || parameter.type == "Object" || parameter.type.StartsWith("Func`1", StringComparison.Ordinal) && parameter.name.ToLowerInvariant().Contains("where");
			if (point != null)
			{
				return plain ? (JSONNode)point : One("RoomPosition", point);
			}
			return plain ? (JSONNode)new JSONString(name ?? "") : One("FindCinematicPos", name ?? "");
		}

		/// <summary>A role argument as it should be written for a parameter: the name for a text one (cinematicId, role), else a call finding the unit ({"FindCinematicUnit": name}).</summary>
		public static JSONNode RoleFor(EncounterSteps.Parameter parameter, string name)
		{
			bool unit = parameter.type.Contains("Unit") || parameter.type.StartsWith("Func`1", StringComparison.Ordinal) && !parameter.name.ToLowerInvariant().Contains("cinematicid") && !parameter.name.ToLowerInvariant().Contains("role");
			return unit ? (JSONNode)One("FindCinematicUnit", name ?? "") : new JSONString(name ?? "");
		}

		/// <summary>The name a role or position argument holds (its text, or the name its finding call takes), or null.</summary>
		public static string NameIn(JSONNode value)
		{
			if (value == null)
			{
				return null;
			}
			if (value.IsString)
			{
				return value.Value;
			}
			string method = Method(value);
			return method == "FindCinematicUnit" || method == "FindCinematicPos" || method == "FindCinematicUnitOptional" ? value[method].Value : null;
		}

		/// <summary>A number as a step writes it.</summary>
		public static JSONNumber NumberNode(double value)
		{
			return new JSONNumber(Math.Round(value, 2));
		}

		/// <summary>Every call of a method anywhere in a tree ({"Method": args} nodes), in the tree's order.</summary>
		public static IEnumerable<JSONNode> Calling(JSONNode tree, string method)
		{
			if (tree == null)
			{
				yield break;
			}
			if (tree.IsObject && tree.HasKey(method) && tree.Count == 1)
			{
				yield return tree;
			}
			if (tree.IsObject || tree.IsArray)
			{
				foreach (JSONNode child in tree.Children)
				{
					foreach (JSONNode found in Calling(child, method))
					{
						yield return found;
					}
				}
			}
		}

		/// <summary>Forgets the game's step list (tests; a mod's step types change it).</summary>
		public static void Forget()
		{
			all = null;
		}
	}
}
