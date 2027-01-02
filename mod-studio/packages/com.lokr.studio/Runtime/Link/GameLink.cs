using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>How far the link to the game has got: no game answering, a game reached but its hello not yet answered, or a game connected.</summary>
	public enum LinkStatus
	{
		NotRunning,
		Connecting,
		Connected
	}

	/// <summary>Where the game is, as its link last told (docs/link.md's state event, with what its hello said); every field empty (Place null) while no game is connected. Never changed once made: the link makes a new one for each change.</summary>
	public sealed class GameState
	{
		/// <summary>The place while the game starts up or changes scenes.</summary>
		public const string Busy = "busy";

		/// <summary>The place at the title screen.</summary>
		public const string Title = "title";

		/// <summary>The place on the atlas (the adventures' choice).</summary>
		public const string Atlas = "atlas";

		/// <summary>The place on an adventure's map.</summary>
		public const string Map = "map";

		/// <summary>The place in a fight.</summary>
		public const string Fight = "fight";

		/// <summary>The place on a fight's victory or defeat screen.</summary>
		public const string AfterFight = "afterFight";

		/// <summary>The place on any other screen.</summary>
		public const string Other = "other";

		/// <summary>No game: every field empty.</summary>
		public static readonly GameState None = new GameState();

		/// <summary>Where the game is (busy, title, atlas, map, fight, afterFight, other), or null while no game is connected.</summary>
		public string Place { get; private set; }

		/// <summary>The game's scene, lower case, or null.</summary>
		public string Scene { get; private set; }

		/// <summary>On the map: the adventure, or null.</summary>
		public string Adventure { get; private set; }

		/// <summary>On the map: the node the run is on, or null.</summary>
		public string Node { get; private set; }

		/// <summary>On the map: whether it waits for the player.</summary>
		public bool Waiting { get; private set; }

		/// <summary>In a fight: its encounter, or null.</summary>
		public string Encounter { get; private set; }

		/// <summary>In a fight: the room being fought, counted from 1 (0 when not told).</summary>
		public int Room { get; private set; }

		/// <summary>In a fight: how many rooms the encounter has (0 when not told).</summary>
		public int Rooms { get; private set; }

		/// <summary>In a fight: whether the fight proper has begun (after its opening cinematic).</summary>
		public bool Fighting { get; private set; }

		/// <summary>In a fight: its round, when the fight counts rounds (0 when it doesn't or before the first).</summary>
		public int Round { get; private set; }

		/// <summary>In a fight: its result so far (none, victory, defeat, leftToMap), or null.</summary>
		public string Result { get; private set; }

		/// <summary>In a fight: whether it is a test fight started by the program.</summary>
		public bool TestFight { get; private set; }

		/// <summary>The party's unit ids where there is one, else empty.</summary>
		public IReadOnlyList<string> Party { get; private set; } = new string[0];

		/// <summary>What the game said it is in its hello: "moddable" or "steam", or null.</summary>
		public string Game { get; private set; }

		/// <summary>The game's version, from its hello, or null.</summary>
		public string Version { get; private set; }

		/// <summary>The content API version the game reads, from its hello, or null.</summary>
		public string ContentApi { get; private set; }

		/// <summary>The folder the game reads mods from, as the game wrote it in its hello, or null.</summary>
		public string ModsFolder { get; private set; }

		/// <summary>The port the game listens on, from its hello (0 when not told).</summary>
		public int Port { get; private set; }

		/// <summary>The link protocol the game speaks, from its hello (2 when it doesn't say: games before protocol 3 always said 2 or nothing).</summary>
		public int Protocol { get; private set; }

		/// <summary>Whether the game is in a fight.</summary>
		public bool InFight => Place == Fight;

		/// <summary>Whether the game is in a test fight whose fight proper has begun, where a party member can be swapped.</summary>
		public bool CanSwap => Place == Fight && Fighting && TestFight;

		/// <summary>The state a state event (or a hello's state) tells, with no hello's fields.</summary>
		public static GameState From(JSONNode state)
		{
			return From(state, None);
		}

		/// <summary>The state a state event (or a hello's state) tells, keeping the hello's fields of another.</summary>
		public static GameState From(JSONNode state, GameState hello)
		{
			GameState read = new GameState
			{
				Place = Text(state["place"]),
				Scene = Text(state["scene"]),
				Adventure = Text(state["adventure"]),
				Node = Text(state["node"]),
				Waiting = state["waiting"].AsBool,
				Encounter = Text(state["encounter"]),
				Room = state["room"].AsInt,
				Rooms = state["rooms"].AsInt,
				Fighting = state["fighting"].AsBool,
				Round = state["round"].AsInt,
				Result = Text(state["result"]),
				TestFight = state["testFight"].AsBool,
				Party = Strings(state["party"])
			};
			return read.WithHelloOf(hello);
		}

		/// <summary>This state with a hello answer's fields (game, version, contentApi, modsFolder, port), and its state when it holds one.</summary>
		public GameState WithHello(JSONNode answer)
		{
			GameState read = answer["state"].IsObject ? From(answer["state"]) : Copy();
			read.Game = Text(answer["game"]);
			read.Version = Text(answer["version"]);
			read.ContentApi = Text(answer["contentApi"]);
			read.ModsFolder = Text(answer["modsFolder"]);
			read.Port = answer["port"].AsInt;
			read.Protocol = answer["protocol"].IsNumber ? answer["protocol"].AsInt : 2;
			return read;
		}

		/// <summary>Whether another state says the same in every field.</summary>
		public bool Same(GameState other)
		{
			return other != null && Place == other.Place && Scene == other.Scene && Adventure == other.Adventure && Node == other.Node && Waiting == other.Waiting && Encounter == other.Encounter && Room == other.Room && Rooms == other.Rooms && Fighting == other.Fighting && Round == other.Round && Result == other.Result && TestFight == other.TestFight && Party.SequenceEqual(other.Party) && Game == other.Game && Version == other.Version && ContentApi == other.ContentApi && ModsFolder == other.ModsFolder && Port == other.Port && Protocol == other.Protocol;
		}

		/// <summary>Takes another state's hello fields into this one (just made); returns it.</summary>
		private GameState WithHelloOf(GameState hello)
		{
			Game = hello.Game;
			Version = hello.Version;
			ContentApi = hello.ContentApi;
			ModsFolder = hello.ModsFolder;
			Port = hello.Port;
			Protocol = hello.Protocol;
			return this;
		}

		/// <summary>A copy of this state.</summary>
		private GameState Copy()
		{
			return (GameState)MemberwiseClone();
		}

		/// <summary>A JSON value's text, or null when it is missing, null or empty.</summary>
		internal static string Text(JSONNode value)
		{
			if (value == null)
			{
				return null;
			}
			string text = value.Value;
			return string.IsNullOrEmpty(text) ? null : text;
		}

		/// <summary>The non-empty strings of a JSON array (none for anything else).</summary>
		internal static IReadOnlyList<string> Strings(JSONNode list)
		{
			List<string> strings = new List<string>();
			if (list != null && list.IsArray)
			{
				foreach (JSONNode item in list.Children)
				{
					string text = Text(item);
					if (text != null)
					{
						strings.Add(text);
					}
				}
			}
			return strings;
		}
	}

	/// <summary>The game's answer to a request (or the link's own when the request couldn't reach the game): ok, or why not in plain words (the game's own words as it sent them; the link's in the language in use), and what the request asked for.</summary>
	public sealed class GameReply
	{
		private readonly bool lost;

		/// <summary>An answer as read from the game (fromGame), or made by the link (lost: the game went before it answered, else no game was connected).</summary>
		internal GameReply(JSONNode json, bool fromGame, bool lost = false)
		{
			Json = json;
			FromGame = fromGame;
			this.lost = lost;
		}

		/// <summary>The answer as the game sent it (type, id, ok, why and the fields the request asks for).</summary>
		public JSONNode Json { get; }

		/// <summary>Whether the game answered (false when the link answered for it: no game, or the game gone before it answered).</summary>
		public bool FromGame { get; }

		/// <summary>The request's type.</summary>
		public string Type => Json["type"].Value;

		/// <summary>The request's id.</summary>
		public int Id => Json["id"].AsInt;

		/// <summary>Whether the game did what was asked.</summary>
		public bool Ok => Json["ok"].AsBool;

		/// <summary>Why not, in plain words in the language in use, or null when it did: its reason code worded (GameRefusal.Words), else the game's own words, or the link's own (GameLink.NotRunningWhy, GameLink.LostWhy) when it answered for the game.</summary>
		public string Why => Ok ? null : !FromGame ? (lost ? GameLink.LostWhy : Json["why"].Value == GameRefusal.OldGame ? GameLink.OldGameWhy : GameLink.NotRunningWhy) : GameRefusal.Of(this).Words();

		/// <summary>Why not, as GameRefusal reads it (its code, values and the game's words), or null when it did.</summary>
		public GameRefusal Refusal => GameRefusal.Of(this);

		/// <summary>A field of the answer.</summary>
		public JSONNode this[string field] => Json[field];

		/// <summary>What the game refreshed in place, as an apply's or reload's answer says (empty for any other answer or a refusal).</summary>
		public GameRefresh Refresh => GameRefresh.From(Ok ? Json : null);

		/// <summary>The link's own answer to a request it didn't send because the game's protocol (its hello's) is older than the request needs (GameLink.Needs): oldGame, with the protocol it needs and the game's.</summary>
		internal static GameReply Old(string type, int id, int needs, int has)
		{
			JSONObject json = new JSONObject();
			json["type"] = type ?? "";
			json["id"] = id;
			json["ok"] = false;
			json["why"] = GameRefusal.OldGame;
			JSONObject values = new JSONObject();
			values["needs"] = needs;
			values["has"] = has;
			json["whyValues"] = values;
			return new GameReply(json, false);
		}

		/// <summary>The link's own answer to a request that didn't reach the game: the game went before answering (lost), or none was connected; its Why is said in the language in use when asked, so it can be made on any thread.</summary>
		internal static GameReply Failed(string type, int id, bool lost)
		{
			JSONObject json = new JSONObject();
			json["type"] = type ?? "";
			json["id"] = id;
			json["ok"] = false;
			json["why"] = lost ? "lost" : "notRunning";
			return new GameReply(json, false, lost);
		}
	}

	/// <summary>One of the problems the game's developer mode lists (a problems event's entry).</summary>
	public sealed class GameProblem
	{
		/// <summary>The mod it is about, or null for the game's own.</summary>
		public string Mod { get; private set; }

		/// <summary>Where it was found (a file, a check), or null.</summary>
		public string Source { get; private set; }

		/// <summary>What it is, in the game's words.</summary>
		public string Text { get; private set; }

		/// <summary>Whether it is only a warning.</summary>
		public bool Warning { get; private set; }

		/// <summary>The problems a problems event lists, in its order.</summary>
		public static IReadOnlyList<GameProblem> ListFrom(JSONNode problems)
		{
			List<GameProblem> list = new List<GameProblem>();
			if (problems != null && problems.IsArray)
			{
				foreach (JSONNode entry in problems.Children)
				{
					list.Add(new GameProblem
					{
						Mod = GameState.Text(entry["mod"]),
						Source = GameState.Text(entry["source"]),
						Text = entry["text"].Value,
						Warning = entry["warning"].AsBool
					});
				}
			}
			return list;
		}
	}

	/// <summary>Splits the bytes read from the game into its lines: UTF-8 (a character split across reads kept whole), each line ended by \n (a \r before it dropped), blank lines passed over.</summary>
	public sealed class GameLinkLines
	{
		/// <summary>The longest line read, in characters; a longer one breaks the link (IOException).</summary>
		public const int MostChars = 16 * 1024 * 1024;

		private readonly Decoder decoder = new UTF8Encoding(false).GetDecoder();

		private readonly StringBuilder line = new StringBuilder();

		private char[] chars = new char[0];

		/// <summary>The lines these bytes end (the start of the next kept for the next read).</summary>
		public List<string> Feed(byte[] bytes, int count)
		{
			List<string> lines = new List<string>();
			int most = decoder.GetCharCount(bytes, 0, count);
			if (chars.Length < most)
			{
				chars = new char[Math.Max(most, 1024)];
			}
			int made = decoder.GetChars(bytes, 0, count, chars, 0);
			for (int i = 0; i < made; i++)
			{
				char c = chars[i];
				if (c != '\n')
				{
					line.Append(c);
					if (line.Length > MostChars)
					{
						throw new IOException("the game sent a line longer than " + MostChars + " characters");
					}
					continue;
				}
				if (line.Length > 0 && line[line.Length - 1] == '\r')
				{
					line.Length--;
				}
				string text = line.ToString();
				line.Length = 0;
				if (text.Trim().Length > 0)
				{
					lines.Add(text);
				}
			}
			return lines;
		}
	}

	/// <summary>The program's link to a running game (docs/link.md): on a thread of its own it connects to 127.0.0.1 at the game's port, trying again every RetryMilliseconds while no game answers, and reads the game's lines; Pump, on the main thread each frame, says hello on connecting, gives each answer to its request's callback, keeps State as the game's events tell and raises this class's events. Send may be called from any thread; callbacks and events always come from Pump. A lost connection fails the requests waiting (FromGame false) and goes back to trying.</summary>
	public sealed partial class GameLink
	{
		/// <summary>The port the game listens on unless told another (the game's StudioLink.DefaultPort).</summary>
		public const int DefaultPort = 47615;

		/// <summary>The program's launch option naming the port (as the game's): -studio-port N.</summary>
		public const string PortOption = "-studio-port";

		/// <summary>How long the link waits before trying again while no game answers, in milliseconds.</summary>
		public const int RetryMilliseconds = 2000;

		/// <summary>The longest a connection attempt is given, in milliseconds.</summary>
		public const int ConnectMilliseconds = 2000;

		/// <summary>How long the link's thread waits for the game's bytes before sending what is queued again, in microseconds.</summary>
		public const int PollMicroseconds = 15000;

		/// <summary>The longest Stop waits for the link's thread to end, in milliseconds.</summary>
		public const int StopMilliseconds = 1500;

		/// <summary>How many times longer the link waits before trying again while another program has the game (the game refused hello with taken): 10 s at the usual 2 s.</summary>
		public const int TakenWaitsLonger = 5;

		/// <summary>The game's reason code for a newcomer while another program has the game (docs/link.md, Connection).</summary>
		public const string TakenCode = "taken";

		/// <summary>The most lines and changes Pump handles in one call; the rest wait for the next.</summary>
		public const int MostPerPump = 500;

		/// <summary>Why a request failed when no game is connected, in the language in use.</summary>
		public static string NotRunningWhy => StudioText.Get("link.why.not_running");

		/// <summary>Why a request failed when the game went before it answered, in the language in use.</summary>
		public static string LostWhy => StudioText.Get("link.why.lost");

		/// <summary>Why a request wasn't sent: the game's link protocol is older than it needs, in the language in use.</summary>
		public static string OldGameWhy => StudioText.Get("link.why.old_game");

		/// <summary>The link protocol this Mod Studio speaks (docs/link.md, Versions): 7 since fightStep (6: mapStep and show scenery; 5: map, assign, check, show atlas, unlock's won and seen and the run's events; 4: commands, runCommand, pressKey and show panel; 3: tavern, level, show options and the context units' levels); said in its hello.</summary>
		public const int ProtocolVersion = 7;

		/// <summary>The protocol a request needs the game to speak: 7 for fightStep, 6 for mapStep and show scenery, 5 for map, assign, check, show atlas and an unlock with won or seen, 4 for commands, runCommand, pressKey and show panel, 3 for tavern, level and show options, else 2 (every game since 2026-12-24).</summary>
		public static int Needs(string type, JSONObject fields)
		{
			if (IsFightSteps(type))
			{
				return FightStepsProtocol;
			}
			if (IsMapSteps(type, fields))
			{
				return MapStepsProtocol;
			}
			if (IsAdventures(type, fields))
			{
				return AdventuresProtocol;
			}
			if (type == "commands" || type == "runCommand" || type == "pressKey" || (type == "show" && fields != null && fields["what"].Value == "panel"))
			{
				return 4;
			}
			if (type == "tavern" || type == "level" || (type == "show" && fields != null && fields["what"].Value == "options"))
			{
				return 3;
			}
			return 2;
		}

		private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

		private readonly int retryMilliseconds;

		private readonly object gate = new object();

		private readonly Dictionary<int, Pending> pending = new Dictionary<int, Pending>();

		private readonly ConcurrentQueue<byte[]> outgoing = new ConcurrentQueue<byte[]>();

		private readonly ConcurrentQueue<Incoming> incoming = new ConcurrentQueue<Incoming>();

		private Thread thread;

		private ManualResetEvent stopSignal;

		private int nextId;

		private int latest;

		private bool linked;

		private volatile int dropAsked;

		private volatile int takenOn;

		private int shown;

		private IReadOnlyList<GameProblem> problems = new GameProblem[0];

		/// <summary>A link to the game listening on a port (DefaultPort unless told; tests use a fake game's), trying again every retryMilliseconds while none answers; Start begins connecting.</summary>
		public GameLink(int port = DefaultPort, int retryMilliseconds = RetryMilliseconds)
		{
			Port = port;
			this.retryMilliseconds = Math.Max(10, retryMilliseconds);
			ProgramVersion = Application.version;
		}

		/// <summary>The port it connects to on 127.0.0.1.</summary>
		public int Port { get; }

		/// <summary>What the link did (connections, requests, answers, the game's events), for a bug report.</summary>
		public GameLinkLog Log { get; } = new GameLinkLog();

		/// <summary>The program's name as its hello gives it.</summary>
		public string Program { get; set; } = StudioApp.ProgramName;

		/// <summary>The program's version as its hello gives it (Application.version when made).</summary>
		public string ProgramVersion { get; set; }

		/// <summary>This link's own name for the game (its hello's instance, made with the link): the game knows it coming back by it, so its own reconnection takes its place and keeps its unsaved files, while another program never throws it off.</summary>
		public string Instance { get; } = Guid.NewGuid().ToString("N");

		/// <summary>Who has the game (its program and version, as the game named them) while the game refuses this link because another program has it (taken); null otherwise.</summary>
		public string TakenBy { get; private set; }

		/// <summary>Whether Start was called and Stop not since.</summary>
		public bool Running => thread != null;

		/// <summary>How far the link has got, as Pump last saw it.</summary>
		public LinkStatus Status { get; private set; } = LinkStatus.NotRunning;

		/// <summary>Whether a game is connected and answered hello.</summary>
		public bool Connected => Status == LinkStatus.Connected;

		/// <summary>Where the game is, as its last state told, with its hello's fields; GameState.None while no game is connected.</summary>
		public GameState State { get; private set; } = GameState.None;

		/// <summary>The problems the game's developer mode lists, as its last problems event told; none while no game is connected.</summary>
		public IReadOnlyList<GameProblem> Problems => problems;

		/// <summary>Raised when Status changes.</summary>
		public event Action ConnectionChanged;

		/// <summary>Raised when State changes.</summary>
		public event Action StateChanged;

		/// <summary>Raised when the game says a fight's first room started (the event: encounter, party, testFight).</summary>
		public event Action<JSONNode> FightStarted;

		/// <summary>Raised when the game says a fight ended (the event: encounter, result, testFight).</summary>
		public event Action<JSONNode> FightEnded;

		/// <summary>Raised when the game says a reload finished (the event: place, fightAgain, mods, notLoaded).</summary>
		public event Action<JSONNode> Reloaded;

		/// <summary>Raised when Problems changes.</summary>
		public event Action ProblemsChanged;

		/// <summary>Raised when the game says it refreshed in place (the refreshed event, after an apply, a reload or its F5; Cause says which).</summary>
		public event Action<GameRefresh> Refreshed;

		/// <summary>The port these command-line arguments name after -studio-port, else DefaultPort.</summary>
		public static int PortFrom(IReadOnlyList<string> args)
		{
			for (int i = 0; i + 1 < args.Count; i++)
			{
				if (args[i] == PortOption && int.TryParse(args[i + 1], out int port) && port > 0 && port < 65536)
				{
					return port;
				}
			}
			return DefaultPort;
		}

		/// <summary>Whether a link to a port may look for a game: always in a player; in the Editor (tests) only on another port than DefaultPort (a fake game's) or when the Editor's command line names -studio-port.</summary>
		public static bool ReachesGames(int port, bool inEditor, IReadOnlyList<string> args)
		{
			if (!inEditor || port != DefaultPort)
			{
				return true;
			}
			for (int i = 0; i + 1 < args.Count; i++)
			{
				if (args[i] == PortOption)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Strings as a JSON array (a request's party, files).</summary>
		public static JSONArray List(IEnumerable<string> items)
		{
			JSONArray list = new JSONArray();
			foreach (string item in items)
			{
				list.Add(item);
			}
			return list;
		}

		/// <summary>Starts connecting on the link's own thread (nothing when already started), and stops when the program quits; in the Unity Editor a link to DefaultPort starts only when the Editor's command line names -studio-port (ReachesGames), so tests never reach a game running on the computer.</summary>
		public void Start()
		{
			if (thread != null)
			{
				return;
			}
			if (!ReachesGames(Port, Application.isEditor, Environment.GetCommandLineArgs()))
			{
				Log.Add("not started: in the Unity Editor the link never looks for a game on the default port 127.0.0.1:" + Port + " (start the Editor with " + PortOption + " N to reach one)");
				return;
			}
			ManualResetEvent stop = new ManualResetEvent(false);
			stopSignal = stop;
			thread = new Thread(() => Run(stop))
			{
				IsBackground = true,
				Name = "Studio game link"
			};
			thread.Start();
			Application.quitting += Stop;
			Log.Add("link started, looking for a game on 127.0.0.1:" + Port);
		}

		/// <summary>Closes the connection and ends the link's thread (waiting at most StopMilliseconds), forgetting the requests waiting (their callbacks never called) and what the game told; no event is raised. Start connects again.</summary>
		public void Stop()
		{
			Thread running = thread;
			if (running == null)
			{
				return;
			}
			Application.quitting -= Stop;
			thread = null;
			Log.Add("link stopped");
			stopSignal.Set();
			running.Join(StopMilliseconds);
			lock (gate)
			{
				pending.Clear();
				linked = false;
				Drain();
			}
			while (incoming.TryDequeue(out Incoming _))
			{
			}
			shown = 0;
			Status = LinkStatus.NotRunning;
			State = GameState.None;
			TakenBy = null;
			problems = new GameProblem[0];
			ForgetRunEvents();
		}

		/// <summary>Sends a request of a type with these fields (type and id among them are the link's) and a new id, returned; answered (if given) gets the game's answer, or the link's own when no game is connected or it goes before answering. Callable from any thread; answered is called from Pump.</summary>
		public int Send(string type, JSONObject fields = null, Action<GameReply> answered = null)
		{
			int id = Interlocked.Increment(ref nextId);
			JSONObject message = new JSONObject();
			message["type"] = type ?? "";
			message["id"] = id;
			if (fields != null)
			{
				foreach (KeyValuePair<string, JSONNode> field in fields.Linq)
				{
					if (field.Key != "type" && field.Key != "id")
					{
						message[field.Key] = field.Value;
					}
				}
			}
			byte[] line = Utf8.GetBytes(message.ToString() + "\n");
			lock (gate)
			{
				Log.Add((linked ? "sent " : "not sent (no game) ") + (type ?? "") + " #" + id + GameLinkLog.Fields(message));
				if (!linked)
				{
					if (answered != null)
					{
						incoming.Enqueue(Incoming.Failed(answered, GameReply.Failed(type, id, false)));
					}
					return id;
				}
				int needs = Needs(type, fields);
				int has = State.Protocol;
				if (Status == LinkStatus.Connected && has < needs)
				{
					Log.Add("not sent (the game speaks protocol " + has + ", " + (type ?? "") + " needs " + needs + ") #" + id);
					if (answered != null)
					{
						incoming.Enqueue(Incoming.Failed(answered, GameReply.Old(type, id, needs, has)));
					}
					return id;
				}
				if (answered != null)
				{
					pending[id] = new Pending { connection = latest, type = type, answered = answered };
				}
				outgoing.Enqueue(line);
			}
			return id;
		}

		/// <summary>Asks the game to read every mod again where it is (reload).</summary>
		public int Reload(Action<GameReply> answered)
		{
			return Send("reload", null, answered);
		}

		/// <summary>Asks the game to read a mod (its folder's name) again where it is, from disk, dropping what was laid over it (reload with mod, and files: paths in the mod's folder, when given).</summary>
		public int Reload(string mod, IEnumerable<string> files, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["mod"] = mod ?? "";
			List<string> paths = files?.Where(f => !string.IsNullOrEmpty(f)).Distinct().ToList();
			if (paths != null && paths.Count > 0)
			{
				fields["files"] = List(paths);
			}
			return Send("reload", fields, answered);
		}

		/// <summary>Asks the game to lay unsaved files over a mod's (its folder's name) in memory and refresh in place (apply): files by their path in the mod's folder with their whole text, files already rewritten on disk to read again (touched), and paths to treat as gone (removed).</summary>
		public int Apply(string mod, IReadOnlyDictionary<string, string> files, IEnumerable<string> touched, IEnumerable<string> removed, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["mod"] = mod ?? "";
			JSONObject texts = new JSONObject();
			if (files != null)
			{
				foreach (KeyValuePair<string, string> file in files.OrderBy(f => f.Key, StringComparer.Ordinal))
				{
					texts[file.Key] = file.Value ?? "";
				}
			}
			fields["files"] = texts;
			fields["touched"] = List((touched ?? Enumerable.Empty<string>()).Distinct().OrderBy(p => p, StringComparer.Ordinal));
			fields["removed"] = List((removed ?? Enumerable.Empty<string>()).Distinct().OrderBy(p => p, StringComparer.Ordinal));
			return Send("apply", fields, answered);
		}

		/// <summary>Asks the game for a test fight of an encounter with a party of unit ids (fight).</summary>
		public int Fight(string encounter, IEnumerable<string> party, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["encounter"] = encounter ?? "";
			fields["party"] = List(party);
			return Send("fight", fields, answered);
		}

		/// <summary>Asks the game to put a unit into the test fight going on in place of a party member (outUnit, its runtime id; else outOf, its unit id; both null: the first) (swap); a swap that ended the turn of the unit it took out (whose turn it was when asked: EndedTurn) is kept for the fight (SwapEndedTurnOf), so its feed files it under that turn.</summary>
		public int Swap(string into, string outOf, Action<GameReply> answered, string outUnit = null)
		{
			JSONObject fields = new JSONObject();
			fields["in"] = into ?? "";
			if (!string.IsNullOrEmpty(outUnit))
			{
				fields["unit"] = RuntimeId(outUnit);
			}
			else if (!string.IsNullOrEmpty(outOf))
			{
				fields["out"] = outOf;
			}
			string turn = Context.Chosen?.TurnUnit;
			int fight = FightNumber;
			return Send("swap", fields, reply =>
			{
				if (EndedTurn(reply.Json, turn) && fight == FightNumber)
				{
					NoteSwapEndedTurn(turn);
				}
				answered?.Invoke(reply);
			});
		}

		/// <summary>Whether a swap the game took (its answer) replaced the unit whose turn it was when it was asked (turn: that unit's runtime id): the game ends that turn first, and the unit swapped in comes in as the next turn starts.</summary>
		public static bool EndedTurn(JSONNode answer, string turn)
		{
			string was = answer != null && answer["ok"].AsBool ? GameState.Text(answer["was"]) : null;
			return was != null && turn != null && was == turn;
		}

		/// <summary>Handles what the link's thread read and noticed since the last call (at most MostPerPump): connections made and lost, answers, events; then the waits (When) that now hold or ran out; call on the main thread each frame. Never throws: a callback's or handler's exception is logged.</summary>
		public void Pump()
		{
			for (int handled = 0; handled < MostPerPump && incoming.TryDequeue(out Incoming item); handled++)
			{
				StudioFrames.Wake();
				try
				{
					Handle(item);
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
			CheckWaits();
		}

		/// <summary>Handles one thing the link's thread queued.</summary>
		private void Handle(Incoming item)
		{
			switch (item.kind)
			{
				case IncomingKind.Up:
					Up(item.connection);
					break;
				case IncomingKind.Down:
					Down(item.connection);
					break;
				case IncomingKind.Failed:
					Answer(item.answered, item.reply);
					break;
				case IncomingKind.Missed:
					Missed();
					break;
				default:
					if (item.connection == shown)
					{
						Line(item.line);
					}
					break;
			}
		}

		/// <summary>A connection made: says hello on it, unless another has been made since.</summary>
		private void Up(int connection)
		{
			lock (gate)
			{
				if (connection != latest || !linked)
				{
					return;
				}
			}
			shown = connection;
			Log.Add("a game answered on 127.0.0.1:" + Port + ", saying hello");
			ForgetRunEvents();
			State = GameState.None;
			Status = LinkStatus.Connecting;
			Raise(ConnectionChanged);
			JSONObject hello = new JSONObject();
			hello["program"] = Program ?? "";
			hello["version"] = ProgramVersion ?? "";
			hello["protocol"] = ProtocolVersion;
			hello["instance"] = Instance;
			hello["pid"] = ProcessId;
			Send("hello", hello, reply => Hello(connection, reply));
		}

		/// <summary>The game's answer to hello on a connection: the game connected, its hello's fields and state kept; a refusal drops the connection (tried again later).</summary>
		private void Hello(int connection, GameReply reply)
		{
			if (connection != shown || Status != LinkStatus.Connecting)
			{
				return;
			}
			if (!reply.Ok)
			{
				if (reply.FromGame)
				{
					GameRefusal refusal = reply.Refusal;
					if (refusal.Code == TakenCode)
					{
						string by = (refusal.Value("program", "") + " " + refusal.Value("version", "")).Trim();
						by = by.Length > 0 ? by : StudioText.Get("link.taken.unnamed");
						if (TakenBy == null)
						{
							Debug.Log("Studio link: another program has the game on 127.0.0.1:" + Port + " (" + by + "); trying again every " + retryMilliseconds * TakenWaitsLonger / 1000f + " s");
						}
						Log.Add("the game is taken by another program (" + by + "): " + reply.Why);
						TakenBy = by;
						takenOn = connection;
					}
					else
					{
						Debug.LogWarning("Studio link: the game on 127.0.0.1:" + Port + " refused hello: " + reply.Why);
						Log.Add("the game refused hello: " + reply.Why);
					}
					dropAsked = connection;
				}
				return;
			}
			if (TakenBy != null)
			{
				Log.Add("the other program let the game go");
			}
			TakenBy = null;
			GameState before = State;
			State = State.WithHello(reply.Json);
			Status = LinkStatus.Connected;
			Log.Add("connected to the " + (State.Game ?? "unknown") + " game " + (State.Version ?? "") + ", content API " + (State.ContentApi ?? "?") + ", reading mods from " + (State.ModsFolder ?? "(not told)"));
			Debug.Log("Studio link: connected to the " + (State.Game ?? "unknown") + " game " + (State.Version ?? "") + " on 127.0.0.1:" + Port + ", reading mods from " + (State.ModsFolder ?? "(not told)"));
			Raise(ConnectionChanged);
			if (!State.Same(before))
			{
				Raise(StateChanged);
			}
		}

		/// <summary>No game answered a connection attempt: one that another program had is gone, so it is no longer said to be taken.</summary>
		private void Missed()
		{
			if (TakenBy == null)
			{
				return;
			}
			Log.Add("no game answers any more; it was taken by " + TakenBy);
			TakenBy = null;
			Raise(ConnectionChanged);
		}

		/// <summary>This process's id, for the game's log (hello's pid), or 0 when it can't be read.</summary>
		private static int ProcessId
		{
			get
			{
				try
				{
					return System.Diagnostics.Process.GetCurrentProcess().Id;
				}
				catch (Exception exception) when (exception is InvalidOperationException || exception is PlatformNotSupportedException || exception is System.ComponentModel.Win32Exception)
				{
					return 0;
				}
			}
		}

		/// <summary>A connection lost: the game gone (when it was the one shown), and the requests waiting on it failed.</summary>
		private void Down(int connection)
		{
			bool wasShown = connection == shown;
			bool hadState = !State.Same(GameState.None);
			bool hadProblems = problems.Count > 0;
			bool wasConnected = Status == LinkStatus.Connected;
			if (wasShown)
			{
				Log.Add(wasConnected ? "the game closed the link" : "the connection was lost before the game said hello");
				shown = 0;
				Status = LinkStatus.NotRunning;
				State = GameState.None;
				problems = new GameProblem[0];
				ForgetRunEvents();
				if (wasConnected)
				{
					Debug.Log("Studio link: the game on 127.0.0.1:" + Port + " closed the link; trying again every " + retryMilliseconds / 1000f + " s");
				}
			}
			List<KeyValuePair<int, Pending>> lost;
			lock (gate)
			{
				lost = pending.Where(p => p.Value.connection == connection).ToList();
				foreach (KeyValuePair<int, Pending> entry in lost)
				{
					pending.Remove(entry.Key);
				}
			}
			foreach (KeyValuePair<int, Pending> entry in lost.OrderBy(e => e.Key))
			{
				Answer(entry.Value.answered, GameReply.Failed(entry.Value.type, entry.Key, true));
			}
			if (!wasShown)
			{
				return;
			}
			Raise(ConnectionChanged);
			if (hadState)
			{
				Raise(StateChanged);
			}
			if (hadProblems)
			{
				Raise(ProblemsChanged);
			}
		}

		/// <summary>A line from the game shown: an answer (it has an id) to its request's callback, else an event.</summary>
		private void Line(string text)
		{
			JSONNode message = null;
			try
			{
				message = JSONNode.Parse(text);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				message = null;
			}
			if (message == null || !message.IsObject)
			{
				Debug.LogWarning("Studio link: the game sent a line that isn't a JSON object: " + (text.Length > 200 ? text.Substring(0, 200) + "…" : text));
				Log.Add("the game sent a line that isn't a JSON object (" + text.Length + " characters)");
				return;
			}
			if (message.HasKey("id"))
			{
				int id = message["id"].AsInt;
				Pending waiting;
				lock (gate)
				{
					if (pending.TryGetValue(id, out waiting))
					{
						pending.Remove(id);
					}
				}
				Log.Add("answer #" + id + (waiting != null ? " to " + waiting.type : "") + GameLinkLog.Fields(message));
				if (waiting != null)
				{
					Answer(waiting.answered, new GameReply(message, true));
				}
				return;
			}
			Log.Add("event " + message["type"].Value + GameLinkLog.Fields(message));
			switch (message["type"].Value)
			{
				case "state":
					GameState read = GameState.From(message, State);
					bool changed = !read.Same(State);
					if (changed)
					{
						State = read;
						Raise(StateChanged);
					}
					StateRead(changed);
					break;
				case "context":
					ReadContext(message);
					break;
				case "action":
					ReadAction(message);
					break;
				case "fightStarted":
					NewFight();
					Raise(FightStarted, message);
					break;
				case "fightEnded":
					ReadFightEnd(message);
					Raise(FightEnded, message);
					break;
				case "reloaded":
					Raise(Reloaded, message);
					break;
				case "problems":
					problems = GameProblem.ListFrom(message["problems"]);
					Raise(ProblemsChanged);
					break;
				case "refreshed":
					Raise(Refreshed, GameRefresh.From(message));
					break;
				case RunEventKinds.Started:
				case RunEventKinds.Reached:
				case RunEventKinds.Ended:
					ReadRunEvent(message);
					break;
				case MapStepDoneEvent:
					ReadMapStepDone(message);
					break;
				case TestFightEndEvent:
					ReadTestFightChoice(message);
					break;
				case FightStepDoneEvent:
					ReadFightStepDone(message);
					break;
			}
			Heard(message);
		}

		/// <summary>The link's thread: connects, serves the connection until it is lost, waits and tries again (TakenWaitsLonger times longer after the game said another program has it: Pump has read the refusal by the end of the first wait, the game having closed its side with it), until stopped; no game answering while it was taken is told to Pump (Missed).</summary>
		private void Run(ManualResetEvent stop)
		{
			while (!stop.WaitOne(0))
			{
				int served = 0;
				try
				{
					TcpClient client = Connect(stop);
					if (client != null)
					{
						served = Serve(client, stop);
					}
					else if (TakenBy != null)
					{
						incoming.Enqueue(Incoming.Missed());
					}
				}
				catch (Exception exception) when (!(exception is ThreadAbortException))
				{
					Debug.LogException(exception);
				}
				if (!stop.WaitOne(retryMilliseconds) && served != 0 && takenOn == served)
				{
					stop.WaitOne(retryMilliseconds * (TakenWaitsLonger - 1));
				}
			}
		}

		/// <summary>A connection to the game, or null when none answers in ConnectMilliseconds (or the link is stopped meanwhile).</summary>
		private TcpClient Connect(WaitHandle stop)
		{
			TcpClient client = new TcpClient(AddressFamily.InterNetwork);
			try
			{
				IAsyncResult attempt = client.BeginConnect(IPAddress.Loopback, Port, null, null);
				if (WaitHandle.WaitAny(new WaitHandle[] { attempt.AsyncWaitHandle, stop }, ConnectMilliseconds) != 0)
				{
					client.Close();
					return null;
				}
				client.EndConnect(attempt);
				client.NoDelay = true;
				return client;
			}
			catch (Exception exception) when (exception is SocketException || exception is IOException || exception is ObjectDisposedException || exception is InvalidOperationException)
			{
				client.Close();
				return null;
			}
		}

		/// <summary>Serves a connection until it is lost, dropped or the link stopped: writes what Send queued, reads the game's lines into the queue Pump handles; its number.</summary>
		private int Serve(TcpClient client, WaitHandle stop)
		{
			int mine;
			lock (gate)
			{
				Drain();
				mine = ++latest;
				linked = true;
			}
			incoming.Enqueue(Incoming.Up(mine));
			GameLinkLines lines = new GameLinkLines();
			byte[] buffer = new byte[16384];
			try
			{
				Socket socket = client.Client;
				NetworkStream stream = client.GetStream();
				while (!stop.WaitOne(0) && dropAsked != mine)
				{
					while (outgoing.TryDequeue(out byte[] data))
					{
						stream.Write(data, 0, data.Length);
					}
					if (!socket.Poll(PollMicroseconds, SelectMode.SelectRead))
					{
						continue;
					}
					int read = stream.Read(buffer, 0, buffer.Length);
					if (read <= 0)
					{
						break;
					}
					foreach (string line in lines.Feed(buffer, read))
					{
						incoming.Enqueue(Incoming.Line(mine, line));
					}
				}
			}
			catch (Exception exception) when (exception is IOException || exception is SocketException || exception is ObjectDisposedException || exception is InvalidOperationException)
			{
			}
			finally
			{
				lock (gate)
				{
					linked = false;
					Drain();
				}
				client.Close();
				incoming.Enqueue(Incoming.Down(mine));
			}
			return mine;
		}

		/// <summary>Forgets what is queued to send; call holding the gate.</summary>
		private void Drain()
		{
			while (outgoing.TryDequeue(out byte[] _))
			{
			}
		}

		/// <summary>Calls a request's callback with its answer, logging its exception.</summary>
		private static void Answer(Action<GameReply> answered, GameReply reply)
		{
			if (answered == null)
			{
				return;
			}
			try
			{
				answered(reply);
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}

		/// <summary>Calls each handler of an event, logging the exception of any.</summary>
		private static void Raise(Action handlers)
		{
			if (handlers == null)
			{
				return;
			}
			foreach (Delegate handler in handlers.GetInvocationList())
			{
				try
				{
					((Action)handler)();
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		}

		/// <summary>Calls each handler of an event with what the game refreshed, logging the exception of any.</summary>
		private static void Raise(Action<GameRefresh> handlers, GameRefresh refresh)
		{
			if (handlers == null)
			{
				return;
			}
			foreach (Delegate handler in handlers.GetInvocationList())
			{
				try
				{
					((Action<GameRefresh>)handler)(refresh);
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		}

		/// <summary>Calls each handler of an event with the game's message, logging the exception of any.</summary>
		private static void Raise(Action<JSONNode> handlers, JSONNode message)
		{
			if (handlers == null)
			{
				return;
			}
			foreach (Delegate handler in handlers.GetInvocationList())
			{
				try
				{
					((Action<JSONNode>)handler)(message);
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		}

		/// <summary>A request waiting for its answer.</summary>
		private sealed class Pending
		{
			/// <summary>The connection it was sent on.</summary>
			public int connection;

			/// <summary>Its type.</summary>
			public string type;

			/// <summary>Its callback.</summary>
			public Action<GameReply> answered;
		}

		/// <summary>What the link's thread queued for Pump.</summary>
		private enum IncomingKind
		{
			Line,
			Up,
			Down,
			Failed,
			Missed
		}

		/// <summary>One thing the link's thread (or Send) queued for Pump: a line read, a connection made or lost, or a request failed without reaching the game.</summary>
		private sealed class Incoming
		{
			/// <summary>What it is.</summary>
			public IncomingKind kind;

			/// <summary>The connection it is about.</summary>
			public int connection;

			/// <summary>The line read.</summary>
			public string line;

			/// <summary>The failed request's callback.</summary>
			public Action<GameReply> answered;

			/// <summary>The failed request's answer.</summary>
			public GameReply reply;

			/// <summary>A line read on a connection.</summary>
			public static Incoming Line(int connection, string line)
			{
				return new Incoming { kind = IncomingKind.Line, connection = connection, line = line };
			}

			/// <summary>A connection made.</summary>
			public static Incoming Up(int connection)
			{
				return new Incoming { kind = IncomingKind.Up, connection = connection };
			}

			/// <summary>A connection lost.</summary>
			public static Incoming Down(int connection)
			{
				return new Incoming { kind = IncomingKind.Down, connection = connection };
			}

			/// <summary>No game answered a connection attempt.</summary>
			public static Incoming Missed()
			{
				return new Incoming { kind = IncomingKind.Missed };
			}

			/// <summary>A request failed without reaching the game.</summary>
			public static Incoming Failed(Action<GameReply> answered, GameReply reply)
			{
				return new Incoming { kind = IncomingKind.Failed, answered = answered, reply = reply };
			}
		}
	}
}
