using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What the check request checks, as its what names it.</summary>
	public static class CheckKinds
	{
		/// <summary>An adventure: its entry and quest assigner.</summary>
		public const string Adventure = "adventure";

		/// <summary>An atlas: its file, polaroids, unlocks, images, music and positions.</summary>
		public const string Atlas = "atlas";

		/// <summary>A quest: its encounters and the adventures offering it.</summary>
		public const string Quest = "quest";

		/// <summary>A map: its build, its graph and the adventures using it.</summary>
		public const string Map = "map";
	}

	/// <summary>The kinds of the run's events (protocol 5), as the game names them.</summary>
	public static class RunEventKinds
	{
		/// <summary>A new run's map was laid out.</summary>
		public const string Started = "runStarted";

		/// <summary>The party reached a node or a stop.</summary>
		public const string Reached = "nodeReached";

		/// <summary>The victory screen finished the run.</summary>
		public const string Ended = "runEnded";
	}

	/// <summary>One of the run's events the game told (protocol 5: runStarted, nodeReached, runEnded), typed: the adventure, and by kind the seed, map and node (started), the node, whether it is a stop, its quest and whether the quest plays there (reached), won or lost (ended).</summary>
	public sealed class RunEvent
	{
		/// <summary>Which event (RunEventKinds).</summary>
		public string Kind { get; private set; }

		/// <summary>The run's adventure, or null.</summary>
		public string Adventure { get; private set; }

		/// <summary>The run's seed (runStarted, when its randomness has one), or null.</summary>
		public string Seed { get; private set; }

		/// <summary>The map's name (runStarted), or null.</summary>
		public string Map { get; private set; }

		/// <summary>The node: the party's at the start (runStarted), the one reached (nodeReached); or null.</summary>
		public string Node { get; private set; }

		/// <summary>Whether the node reached is a stop between two nodes.</summary>
		public bool Stop { get; private set; }

		/// <summary>The quest on the node reached, or null.</summary>
		public string Quest { get; private set; }

		/// <summary>Whether that quest plays there.</summary>
		public bool Plays { get; private set; }

		/// <summary>How the run ended (runEnded): won or lost; else null.</summary>
		public string Result { get; private set; }

		/// <summary>Whether the run ended won.</summary>
		public bool Won => Result == "won";

		/// <summary>An event as the game sent it.</summary>
		public static RunEvent From(JSONNode message)
		{
			return new RunEvent
			{
				Kind = GameState.Text(message["type"]),
				Adventure = GameState.Text(message["adventure"]),
				Seed = GameState.Text(message["seed"]),
				Map = GameState.Text(message["map"]),
				Node = GameState.Text(message["node"]),
				Stop = message["stop"].AsBool,
				Quest = GameState.Text(message["quest"]),
				Plays = message["plays"].AsBool,
				Result = GameState.Text(message["result"])
			};
		}
	}

	/// <summary>A node of a map as the game laid it out (the map request's nodes, the assign request's): its id, whether it is a stop on a road, where it is, its quest and that quest's kind flag, the quest group it drew from, why it got its quest (and, for the adventure's default, because), its place in the draw, whether it was visited, resolved and revealed.</summary>
	public sealed class LaidNode
	{
		/// <summary>The node's id.</summary>
		public string Node { get; private set; }

		/// <summary>Whether it is a stop between two nodes.</summary>
		public bool Stop { get; private set; }

		/// <summary>Where it is, from the map's root as map.json gives it; null when not told (assign).</summary>
		public Vector2? Position { get; private set; }

		/// <summary>Its quest, or null.</summary>
		public string Quest { get; private set; }

		/// <summary>The node's kind (C, N, SS, ST, SR) or its quest's node flag, or null.</summary>
		public string Kind { get; private set; }

		/// <summary>The quest group it drew from, or null.</summary>
		public string Group { get; private set; }

		/// <summary>Why it got its quest: forced, group, extra, default, unlisted or other; null when not told.</summary>
		public string Why { get; private set; }

		/// <summary>Why the adventure's default quest went there (empty, used, limit, kind), or null.</summary>
		public string Because { get; private set; }

		/// <summary>Its place in the draw's shuffled order, or null.</summary>
		public int? Order { get; private set; }

		/// <summary>Whether the party has been there.</summary>
		public bool Visited { get; private set; }

		/// <summary>Whether its quest was played out.</summary>
		public bool Resolved { get; private set; }

		/// <summary>Whether the map shows it.</summary>
		public bool Revealed { get; private set; }

		/// <summary>The nodes of a list, in its order.</summary>
		public static IReadOnlyList<LaidNode> ListFrom(JSONNode list)
		{
			List<LaidNode> nodes = new List<LaidNode>();
			if (list == null || !list.IsArray)
			{
				return nodes;
			}
			foreach (JSONNode entry in list.Children.Where(e => e != null && e.IsObject))
			{
				nodes.Add(new LaidNode
				{
					Node = GameState.Text(entry["node"]),
					Stop = entry["stop"].AsBool,
					Position = Point(entry["position"]),
					Quest = GameState.Text(entry["quest"]),
					Kind = GameState.Text(entry["kind"]),
					Group = GameState.Text(entry["group"]),
					Why = GameState.Text(entry["why"]),
					Because = GameState.Text(entry["because"]),
					Order = entry["order"].IsNumber ? entry["order"].AsInt : (int?)null,
					Visited = entry["visited"].AsBool,
					Resolved = entry["resolved"].AsBool,
					Revealed = entry["revealed"].AsBool
				});
			}
			return nodes;
		}

		/// <summary>An [x, y] point, or null for anything else.</summary>
		public static Vector2? Point(JSONNode value)
		{
			return value != null && value.IsArray && value.Count >= 2 && value[0].IsNumber && value[1].IsNumber ? new Vector2(value[0].AsFloat, value[1].AsFloat) : (Vector2?)null;
		}
	}

	/// <summary>A road of a run's map as the game laid it out: the two nodes it joins and, when asked, its path.</summary>
	public sealed class LaidRoad
	{
		/// <summary>The node it starts at.</summary>
		public string From { get; private set; }

		/// <summary>The node it ends at.</summary>
		public string To { get; private set; }

		/// <summary>Its path's points from the map's root (none when not asked).</summary>
		public IReadOnlyList<Vector2> Points { get; private set; } = new Vector2[0];

		/// <summary>The roads of a list, in its order.</summary>
		public static IReadOnlyList<LaidRoad> ListFrom(JSONNode list)
		{
			List<LaidRoad> roads = new List<LaidRoad>();
			if (list == null || !list.IsArray)
			{
				return roads;
			}
			foreach (JSONNode entry in list.Children.Where(e => e != null && e.IsObject))
			{
				List<Vector2> points = new List<Vector2>();
				if (entry["points"].IsArray)
				{
					foreach (JSONNode point in entry["points"].Children)
					{
						Vector2? at = LaidNode.Point(point);
						if (at.HasValue)
						{
							points.Add(at.Value);
						}
					}
				}
				roads.Add(new LaidRoad { From = GameState.Text(entry["from"]), To = GameState.Text(entry["to"]), Points = points });
			}
			return roads;
		}
	}

	/// <summary>The game's answer to map (protocol 5): the run in progress's map as laid out (its adventure, map, seed, start, boss, the party's node, every node and road), or why not (noRun, unknownMap).</summary>
	public sealed class RunMapAnswer
	{
		/// <summary>The answer as it came.</summary>
		public GameReply Reply { get; private set; }

		/// <summary>Whether the game answered with the map.</summary>
		public bool Ok => Reply.Ok;

		/// <summary>The run's adventure.</summary>
		public string Adventure { get; private set; }

		/// <summary>Its map's name.</summary>
		public string Map { get; private set; }

		/// <summary>The run's seed, or null.</summary>
		public string Seed { get; private set; }

		/// <summary>The start node.</summary>
		public string Start { get; private set; }

		/// <summary>The boss node.</summary>
		public string Boss { get; private set; }

		/// <summary>The node the party is on.</summary>
		public string Party { get; private set; }

		/// <summary>The nodes and stops, in the map's order.</summary>
		public IReadOnlyList<LaidNode> Nodes { get; private set; } = new LaidNode[0];

		/// <summary>The roads, each part between two neighbours.</summary>
		public IReadOnlyList<LaidRoad> Roads { get; private set; } = new LaidRoad[0];

		/// <summary>The typed answer of a map reply.</summary>
		public static RunMapAnswer From(GameReply reply)
		{
			RunMapAnswer read = new RunMapAnswer { Reply = reply };
			if (!reply.Ok)
			{
				return read;
			}
			read.Adventure = GameState.Text(reply["adventure"]);
			read.Map = GameState.Text(reply["map"]);
			read.Seed = GameState.Text(reply["seed"]);
			read.Start = GameState.Text(reply["start"]);
			read.Boss = GameState.Text(reply["boss"]);
			read.Party = GameState.Text(reply["party"]);
			read.Nodes = LaidNode.ListFrom(reply["nodes"]);
			read.Roads = LaidRoad.ListFrom(reply["roads"]);
			return read;
		}
	}

	/// <summary>The game's answer to assign (protocol 5): an adventure's quest layout for a seed without playing it (its map, each node's quest with why, the global quests), or why not (noProfile, badSeed, unknownAdventure, unknownMap).</summary>
	public sealed class LayoutAnswer
	{
		/// <summary>The answer as it came.</summary>
		public GameReply Reply { get; private set; }

		/// <summary>Whether the game answered with the layout.</summary>
		public bool Ok => Reply.Ok;

		/// <summary>The adventure.</summary>
		public string Adventure { get; private set; }

		/// <summary>The seed the layout is for (the one asked, or the new one the game drew).</summary>
		public string Seed { get; private set; }

		/// <summary>The adventure's map.</summary>
		public string Map { get; private set; }

		/// <summary>The nodes with their quests, in the map's order.</summary>
		public IReadOnlyList<LaidNode> Nodes { get; private set; } = new LaidNode[0];

		/// <summary>The adventure's global quests.</summary>
		public IReadOnlyList<string> GlobalQuests { get; private set; } = new string[0];

		/// <summary>The quest on a node, or null.</summary>
		public string QuestOn(string node)
		{
			return Nodes.FirstOrDefault(n => n.Node == node)?.Quest;
		}

		/// <summary>The typed answer of an assign reply.</summary>
		public static LayoutAnswer From(GameReply reply)
		{
			LayoutAnswer read = new LayoutAnswer { Reply = reply };
			if (!reply.Ok)
			{
				return read;
			}
			read.Adventure = GameState.Text(reply["adventure"]);
			read.Seed = GameState.Text(reply["seed"]);
			read.Map = GameState.Text(reply["map"]);
			read.Nodes = LaidNode.ListFrom(reply["nodes"]);
			read.GlobalQuests = GameState.Strings(reply["globalQuests"]);
			return read;
		}
	}

	/// <summary>One thing the game's check found: error, warning or info, which check, its words (the game's, in English).</summary>
	public sealed class CheckLine
	{
		/// <summary>An error: the game leaves it out or it can never work.</summary>
		public const string Error = "error";

		/// <summary>A warning.</summary>
		public const string Warning = "warning";

		/// <summary>How bad it is (Error, Warning, info).</summary>
		public string Severity { get; private set; }

		/// <summary>The check that found it (file, polaroids, unlocks, images, music, positions, map, quests...).</summary>
		public string Check { get; private set; }

		/// <summary>What it found, in the game's words.</summary>
		public string Message { get; private set; }

		/// <summary>Whether it is an error.</summary>
		public bool IsError => Severity == Error;

		/// <summary>The findings of a list, in its order.</summary>
		public static IReadOnlyList<CheckLine> ListFrom(JSONNode list)
		{
			List<CheckLine> lines = new List<CheckLine>();
			if (list == null || !list.IsArray)
			{
				return lines;
			}
			foreach (JSONNode entry in list.Children.Where(e => e != null && e.IsObject))
			{
				lines.Add(new CheckLine { Severity = GameState.Text(entry["severity"]) ?? Error, Check = GameState.Text(entry["check"]), Message = GameState.Text(entry["message"]) ?? "" });
			}
			return lines;
		}
	}

	/// <summary>The game's answer to check (protocol 5): its checks of an adventure, atlas, quest or map on the content as it has it loaded (the mods and what was applied laid over them), as a report: its subject, whether it found no errors, how many errors and warnings, each finding; or why it didn't check (noProfile, unknownWhat).</summary>
	public sealed class CheckAnswer
	{
		/// <summary>The answer as it came.</summary>
		public GameReply Reply { get; private set; }

		/// <summary>Whether the game checked it (not whether it found nothing: Clean).</summary>
		public bool Ok => Reply.Ok;

		/// <summary>What was checked (CheckKinds).</summary>
		public string What { get; private set; }

		/// <summary>Its id.</summary>
		public string Id { get; private set; }

		/// <summary>The report's subject, in the game's words.</summary>
		public string Subject { get; private set; }

		/// <summary>Whether the game found no errors.</summary>
		public bool Clean { get; private set; }

		/// <summary>How many errors it found.</summary>
		public int Errors { get; private set; }

		/// <summary>How many warnings it found.</summary>
		public int Warnings { get; private set; }

		/// <summary>What it found, in the game's order.</summary>
		public IReadOnlyList<CheckLine> Findings { get; private set; } = new CheckLine[0];

		/// <summary>The typed answer of a check reply.</summary>
		public static CheckAnswer From(GameReply reply)
		{
			CheckAnswer read = new CheckAnswer { Reply = reply, What = GameState.Text(reply["what"]) };
			read.Id = read.What == null ? null : GameState.Text(reply[read.What]);
			if (!reply.Ok)
			{
				return read;
			}
			JSONNode report = reply["report"];
			read.Subject = GameState.Text(report["subject"]);
			read.Findings = CheckLine.ListFrom(report["findings"]);
			read.Errors = report["errors"].IsNumber ? report["errors"].AsInt : read.Findings.Count(f => f.IsError);
			read.Warnings = report["warnings"].IsNumber ? report["warnings"].AsInt : read.Findings.Count(f => f.Severity == CheckLine.Warning);
			read.Clean = report.HasKey("ok") ? report["ok"].AsBool : read.Errors == 0;
			return read;
		}
	}

	/// <summary>The game's answer to show atlas (protocol 5): the atlas shown and every page's atlas in the arrows' order, or why not (notOnAtlas, unknownAtlas with the pages, busy, waitsForClick).</summary>
	public sealed class AtlasAnswer
	{
		/// <summary>The answer as it came.</summary>
		public GameReply Reply { get; private set; }

		/// <summary>Whether the game shows the page.</summary>
		public bool Ok => Reply.Ok;

		/// <summary>The atlas shown now, or null.</summary>
		public string Page { get; private set; }

		/// <summary>Every page's atlas, in the arrows' order (an unknownAtlas refusal's too).</summary>
		public IReadOnlyList<string> Pages { get; private set; } = new string[0];

		/// <summary>The typed answer of a show atlas reply.</summary>
		public static AtlasAnswer From(GameReply reply)
		{
			JSONNode pages = reply["pages"];
			GameRefusal refusal = reply.Ok ? null : reply.Refusal;
			if ((pages == null || !pages.IsArray) && refusal != null)
			{
				pages = refusal.ValueNode("pages");
			}
			return new AtlasAnswer { Reply = reply, Page = reply.Ok ? GameState.Text(reply["page"]) : null, Pages = GameState.Strings(pages) };
		}
	}

	/// <summary>The link's adventure, map and atlas requests and the run's events (protocol 5, docs/link.md): show atlas (an atlas's page), map (the run's map as laid out), assign (a seed's quest layout without playing), check (the game's checks), unlock's won and seen (an adventure won, an unlock shown again), and runStarted, nodeReached and runEnded kept (the last MostRunEvents) and raised; each answered typed. Sent to a game of protocol 4 or older, the link answers oldGame itself.</summary>
	public sealed partial class GameLink
	{
		/// <summary>The map request's type.</summary>
		public const string MapRequest = "map";

		/// <summary>The assign request's type.</summary>
		public const string AssignRequest = "assign";

		/// <summary>The check request's type.</summary>
		public const string CheckRequest = "check";

		/// <summary>The protocol these requests need the game to speak.</summary>
		public const int AdventuresProtocol = 5;

		/// <summary>How many of the run's events are kept.</summary>
		public const int MostRunEvents = 40;

		private readonly List<RunEvent> runEvents = new List<RunEvent>();

		/// <summary>Raised when the game says a new run's map was laid out (runStarted).</summary>
		public event Action<RunEvent> RunStarted;

		/// <summary>Raised when the game says the party reached a node or stop (nodeReached).</summary>
		public event Action<RunEvent> NodeReached;

		/// <summary>Raised when the game says the victory screen finished the run (runEnded).</summary>
		public event Action<RunEvent> RunEnded;

		/// <summary>The run's events the game told on this connection, the oldest first (at most MostRunEvents); none while no game is connected.</summary>
		public IReadOnlyList<RunEvent> RunEvents => runEvents;

		/// <summary>Whether the game speaks protocol 5 (its adventure requests and the run's events).</summary>
		public bool KnowsAdventures => Connected && State.Protocol >= AdventuresProtocol;

		/// <summary>Whether a request is one of protocol 5's: map, assign, check, show atlas, an unlock with won or seen.</summary>
		public static bool IsAdventures(string type, JSONObject fields)
		{
			return type == MapRequest || type == AssignRequest || type == CheckRequest || (type == "show" && fields != null && fields["what"].Value == "atlas") || (type == UnlockRequest && fields != null && (fields.HasKey("won") || fields.HasKey("seen")));
		}

		/// <summary>Asks the game to show an atlas's page as its arrows do (show what: atlas): the camera kept in the page's box, its polaroids' states played, its music.</summary>
		public int ShowAtlas(string atlas, Action<AtlasAnswer> answered)
		{
			JSONObject fields = new JSONObject();
			fields["what"] = "atlas";
			fields["atlas"] = atlas ?? "";
			return Send("show", fields, reply => answered?.Invoke(AtlasAnswer.From(reply)));
		}

		/// <summary>Shows an atlas's page wherever the game is: at the atlas at once (show atlas), else the game taken to its atlas first (goto atlas: a test profile's) and the page shown once it is there with nothing waiting for a click on it (an unlock reveal; at most seconds); answered with the last answer (the goto's refusal, or the show's: waitsForClick when the click never came).</summary>
		public void ShowAtlasPage(string atlas, float seconds, Action<AtlasAnswer> answered)
		{
			if (Context.Place == GameState.Atlas && Context.Waiting == null)
			{
				ShowAtlas(atlas, answered);
				return;
			}
			Action show = () => When(() => Context.Place == GameState.Atlas && Context.Waiting == null, seconds, clear => ShowAtlas(atlas, answered));
			if (Context.Place == GameState.Atlas)
			{
				show();
				return;
			}
			GoToAtlas(reply =>
			{
				if (!reply.Ok)
				{
					answered?.Invoke(AtlasAnswer.From(reply));
					return;
				}
				show();
			});
		}

		/// <summary>Asks the game for the run in progress's map as laid out (map), each road's path too when points.</summary>
		public int RunMap(bool points, Action<RunMapAnswer> answered)
		{
			JSONObject fields = new JSONObject();
			if (points)
			{
				fields["points"] = true;
			}
			return Send(MapRequest, fields, reply => answered?.Invoke(RunMapAnswer.From(reply)));
		}

		/// <summary>Asks the game for an adventure's quest layout for a seed (null: a new one) without playing it (assign): the same layout goto adventure with that seed gets, on the content as the game has it now.</summary>
		public int Assign(string adventure, int? seed, Action<LayoutAnswer> answered)
		{
			JSONObject fields = new JSONObject();
			fields["adventure"] = adventure ?? "";
			if (seed.HasValue)
			{
				fields["seed"] = seed.Value;
			}
			return Send(AssignRequest, fields, reply => answered?.Invoke(LayoutAnswer.From(reply)));
		}

		/// <summary>Asks the game for its checks of an adventure, an atlas, a quest or a map (CheckKinds) on the content as it has it loaded (check), the thing named under its kind's name.</summary>
		public int Check(string what, string id, Action<CheckAnswer> answered)
		{
			JSONObject fields = new JSONObject();
			fields["what"] = what ?? "";
			fields[string.IsNullOrEmpty(what) ? CheckKinds.Adventure : what] = id ?? "";
			return Send(CheckRequest, fields, reply => answered?.Invoke(CheckAnswer.From(reply)));
		}

		/// <summary>Asks the game to note an adventure won as a real win records it, unlocking it first (unlock on, won true: its victory achievements, so what they unlock and the polaroids it gates unlock), or its win cleared (won false, its unlock left as it is), on the test profile.</summary>
		public int WinAdventure(string adventure, bool won, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["what"] = UnlockKinds.Adventure;
			fields[UnlockKinds.Adventure] = adventure ?? "";
			if (won)
			{
				fields["on"] = true;
			}
			fields["won"] = won;
			return Send(UnlockRequest, fields, answered);
		}

		/// <summary>Asks the game to show an adventure's or a hero's unlock again (unlock seen false, its unlock left as it is: one still locked shows nothing): the atlas's unlock reveal plays it the next time the atlas opens (goto atlas).</summary>
		public int ReplayUnlock(string what, string id, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["what"] = what ?? UnlockKinds.Adventure;
			fields[string.IsNullOrEmpty(what) ? UnlockKinds.Adventure : what] = id ?? "";
			fields["seen"] = false;
			return Send(UnlockRequest, fields, answered);
		}

		/// <summary>A seed of an answer (an assign's, a goto's) as a number, or null.</summary>
		public static int? SeedOf(string seed)
		{
			return int.TryParse(seed ?? "", NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ? number : (int?)null;
		}

		/// <summary>A run's event heard: kept (the last MostRunEvents) and raised.</summary>
		private void ReadRunEvent(JSONNode message)
		{
			RunEvent happened = RunEvent.From(message);
			runEvents.Add(happened);
			if (runEvents.Count > MostRunEvents)
			{
				runEvents.RemoveAt(0);
			}
			switch (happened.Kind)
			{
				case RunEventKinds.Started:
					Raise(RunStarted, happened);
					break;
				case RunEventKinds.Reached:
					Raise(NodeReached, happened);
					break;
				case RunEventKinds.Ended:
					Raise(RunEnded, happened);
					break;
			}
		}

		/// <summary>Forgets the run's events (the game gone, or a new one connected).</summary>
		private void ForgetRunEvents()
		{
			runEvents.Clear();
			ForgetMapSteps();
			ForgetFightSteps();
		}

		/// <summary>Calls each handler of a run's event with it, logging the exception of any.</summary>
		private void Raise(Action<RunEvent> handlers, RunEvent happened)
		{
			if (handlers == null)
			{
				return;
			}
			foreach (Action<RunEvent> handler in handlers.GetInvocationList())
			{
				try
				{
					handler(happened);
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		}
	}
}
