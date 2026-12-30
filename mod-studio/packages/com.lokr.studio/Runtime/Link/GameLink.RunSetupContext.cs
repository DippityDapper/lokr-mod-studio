using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>A hero of a run's party as the context tells it: its roster id, level and XP.</summary>
	public sealed class RunPartyHero
	{
		/// <summary>Its roster id.</summary>
		public string Hero { get; internal set; }

		/// <summary>Its level in the run (0 when not told).</summary>
		public int Level { get; internal set; }

		/// <summary>Its XP in the run.</summary>
		public int Xp { get; internal set; }
	}

	/// <summary>A hero of the active profile's roster as the context tells it: its roster id, whether it is unlocked and its level.</summary>
	public sealed class RosterHero
	{
		/// <summary>Its roster id.</summary>
		public string Hero { get; internal set; }

		/// <summary>Whether it is unlocked on the profile.</summary>
		public bool Unlocked { get; internal set; }

		/// <summary>Its level on the profile.</summary>
		public int Level { get; internal set; }
	}

	/// <summary>The run going on as the context's run tells it: the adventure, seed, node and ways on, gold, gems, food, fame, difficulty, the party and the items carried.</summary>
	public sealed class RunFacts
	{
		/// <summary>The adventure.</summary>
		public string Adventure { get; internal set; }

		/// <summary>The run's seed, as the game wrote it.</summary>
		public string Seed { get; internal set; }

		/// <summary>The node the run is on.</summary>
		public string Node { get; internal set; }

		/// <summary>The nodes it can go on to.</summary>
		public IReadOnlyList<string> Ways { get; internal set; } = new string[0];

		/// <summary>Its gold.</summary>
		public int Gold { get; internal set; }

		/// <summary>Its gems.</summary>
		public int Gems { get; internal set; }

		/// <summary>Its food.</summary>
		public int Food { get; internal set; }

		/// <summary>Its fame.</summary>
		public int Fame { get; internal set; }

		/// <summary>Its difficulty, as the game wrote it.</summary>
		public string Difficulty { get; internal set; }

		/// <summary>Its party, in order.</summary>
		public IReadOnlyList<RunPartyHero> Party { get; internal set; } = new RunPartyHero[0];

		/// <summary>The item ids carried, one entry per item (an id twice for two).</summary>
		public IReadOnlyList<string> Items { get; internal set; } = new string[0];

		/// <summary>The value of a run change's amount (RunChanges.SetGold, SetGems, SetFood, SetFame), 0 for another.</summary>
		public int Amount(string change)
		{
			switch (change)
			{
				case RunChanges.SetGold:
					return Gold;
				case RunChanges.SetGems:
					return Gems;
				case RunChanges.SetFood:
					return Food;
				case RunChanges.SetFame:
					return Fame;
				default:
					return 0;
			}
		}

		/// <summary>The run a context's run object (or a run answer's) tells, or null when there is none (or it says none is in progress): its party by roster id (its unique id when it gives one), its items one entry each (an item's count given or not).</summary>
		public static RunFacts From(JSONNode run)
		{
			if (run == null || !run.IsObject || (run.HasKey("inProgress") && !run["inProgress"].AsBool))
			{
				return null;
			}
			List<RunPartyHero> party = new List<RunPartyHero>();
			if (run["party"].IsArray)
			{
				foreach (JSONNode hero in run["party"].Children)
				{
					string id = hero.IsObject ? GameState.Text(hero["unique"]) ?? GameState.Text(hero["hero"]) : GameState.Text(hero);
					if (id != null)
					{
						party.Add(new RunPartyHero { Hero = id, Level = hero.IsObject ? hero["level"].AsInt : 0, Xp = hero.IsObject ? hero["xp"].AsInt : 0 });
					}
				}
			}
			List<string> items = new List<string>();
			if (run["items"].IsArray)
			{
				foreach (JSONNode item in run["items"].Children)
				{
					string id = item.IsObject ? GameState.Text(item["item"]) : GameState.Text(item);
					int count = item.IsObject && item.HasKey("count") ? Math.Max(0, item["count"].AsInt) : 1;
					for (int i = 0; id != null && i < count; i++)
					{
						items.Add(id);
					}
				}
			}
			return new RunFacts
			{
				Adventure = GameState.Text(run["adventure"]),
				Seed = GameState.Text(run["seed"]),
				Node = GameState.Text(run["node"]),
				Ways = GameState.Strings(run["ways"]),
				Gold = run["gold"].AsInt,
				Gems = run["gems"].AsInt,
				Food = run["food"].AsInt,
				Fame = run["fame"].AsInt,
				Difficulty = GameState.Text(run["difficulty"]),
				Party = party,
				Items = items
			};
		}
	}

	/// <summary>What the test controls (profiles, Go to, Run) read of the game: whether its context was heard, the place, the profile it is on (the latest the context or a profile answer said), its roster, the run going on, the map's node and ways on, and the cutscene playing; None while no game is connected. Never changed once made.</summary>
	public sealed class RunSetupContext
	{
		/// <summary>No game, nothing told.</summary>
		public static readonly RunSetupContext None = new RunSetupContext();

		/// <summary>Whether the game sent a context on this connection (false: an older game, or not yet).</summary>
		public bool Told { get; private set; }

		/// <summary>The place, as the context said (null when not told).</summary>
		public string Place { get; private set; }

		/// <summary>The profile the game is on (ActiveProfile.Unknown while not told).</summary>
		public ActiveProfile Profile { get; private set; } = ActiveProfile.Unknown;

		/// <summary>The active profile's roster, as the context said.</summary>
		public IReadOnlyList<RosterHero> Roster { get; private set; } = new RosterHero[0];

		/// <summary>The run going on, or null (none, or not told).</summary>
		public RunFacts Run { get; private set; }

		/// <summary>On the map: the node the run is on, or null.</summary>
		public string Node { get; private set; }

		/// <summary>On the map: the nodes the run can go on to.</summary>
		public IReadOnlyList<string> Ways { get; private set; } = new string[0];

		/// <summary>The cutscene or comic playing (its name, else its kind), or null.</summary>
		public string Cutscene { get; private set; }

		/// <summary>Whether the cutscene playing can be skipped (a comic always; a cinematic when it says so).</summary>
		public bool CutsceneSkippable { get; private set; }

		/// <summary>Whether the game said no run is going on (its context or a run answer; false while not told).</summary>
		public bool NoRun => runTold && Run == null;

		/// <summary>The facts a context event tells (null: none heard yet), with the profile the game said last (the context's own, or a later profile answer's) when it is known, and the run a later run answer gave (answered, when one did) in place of the context's.</summary>
		public static RunSetupContext From(JSONNode context, ActiveProfile latest, JSONNode answered = null)
		{
			ActiveProfile known = latest != null && latest.Known ? latest : null;
			RunSetupContext made = From(context, known);
			if (answered != null)
			{
				made.Run = RunFacts.From(answered);
				made.runTold = true;
				if (made.Run != null && !made.Told)
				{
					made.Node = made.Run.Node;
					made.Ways = made.Run.Ways;
				}
			}
			return made;
		}

		private bool runTold;

		/// <summary>The facts a context event alone tells, with a known profile in place of its own.</summary>
		private static RunSetupContext From(JSONNode context, ActiveProfile known)
		{
			if (context == null || !context.IsObject)
			{
				return new RunSetupContext { Profile = known ?? ActiveProfile.Unknown };
			}
			RunSetupContext made = new RunSetupContext { Told = true, runTold = true, Place = GameState.Text(context["place"]) };
			made.Profile = known ?? ActiveProfile.From(context["profile"]);
			List<RosterHero> roster = new List<RosterHero>();
			JSONNode heroes = context["profile"]["roster"];
			if (heroes.IsArray)
			{
				foreach (JSONNode hero in heroes.Children)
				{
					string id = GameState.Text(hero["hero"]);
					if (id != null)
					{
						roster.Add(new RosterHero { Hero = id, Unlocked = hero["unlocked"].AsBool, Level = hero["level"].AsInt });
					}
				}
			}
			made.Roster = roster;
			made.Run = RunFacts.From(context["run"]);
			JSONNode select = context["select"];
			made.Node = GameState.Text(select["node"]) ?? made.Run?.Node;
			IReadOnlyList<string> ways = GameState.Strings(select["ways"]);
			made.Ways = ways.Count > 0 ? ways : made.Run?.Ways ?? new string[0];
			JSONNode layers = context["layers"];
			if (layers.IsArray)
			{
				JSONNode playing = layers.Children.LastOrDefault(l => l["kind"].Value == "cinematic" || l["kind"].Value == "comic");
				if (playing != null)
				{
					made.Cutscene = GameState.Text(playing["name"]) ?? GameState.Text(playing["id"]) ?? playing["kind"].Value;
					made.CutsceneSkippable = playing["kind"].Value == "comic" || !playing.HasKey("skippable") || playing["skippable"].AsBool;
				}
			}
			return made;
		}
	}

	/// <summary>The link's side of the test controls: the context's facts they read (RunSetup, kept from each context event the game sends and each profile answer), and RunSetupChanged when they change.</summary>
	public sealed partial class GameLink
	{
		private JSONNode heardContext;

		private int heardOn;

		private ActiveProfile latestProfile = ActiveProfile.Unknown;

		private int latestOn;

		private RunSetupContext runSetupFacts;

		private int factsOn;

		private JSONNode answeredRun;

		private int answeredRunOn;

		private bool answeredRunLater;

		/// <summary>Raised when RunSetup may have changed: a context heard, a profile answer, the profile switched.</summary>
		public event Action RunSetupChanged;

		/// <summary>What the test controls read of the game now (RunSetupContext.None while no game is connected).</summary>
		public RunSetupContext RunSetup
		{
			get
			{
				if (!Connected || shown == 0)
				{
					return RunSetupContext.None;
				}
				if (runSetupFacts == null || factsOn != shown)
				{
					runSetupFacts = RunSetupContext.From(heardOn == shown ? heardContext : null, latestOn == shown ? latestProfile : ActiveProfile.Unknown, answeredRunOn == shown && answeredRunLater ? answeredRun : null);
					factsOn = shown;
				}
				return runSetupFacts;
			}
		}

		/// <summary>A request's callback that first keeps the run its answer gives (run, or a restored snapshot's), so the test controls show it until a later context, then calls answered.</summary>
		private Action<GameReply> Ran(Action<GameReply> answered)
		{
			return reply =>
			{
				if (reply.Ok && reply["run"].IsObject)
				{
					answeredRun = reply["run"];
					answeredRunOn = shown;
					answeredRunLater = true;
					runSetupFacts = null;
					Raise(RunSetupChanged);
				}
				answered?.Invoke(reply);
			};
		}

		/// <summary>Forgets the run a run answer gave (a new run started, another profile used), so it isn't shown for the next.</summary>
		private void ForgetRun()
		{
			if (answeredRunLater)
			{
				answeredRunLater = false;
				answeredRun = null;
				runSetupFacts = null;
				Raise(RunSetupChanged);
			}
		}

		/// <summary>An event line from the game, after the link's own handling (which reads it first, as reading a missing field of the game's JSON adds it): a context kept (and its profile as the latest said) for RunSetup.</summary>
		private void Heard(JSONNode message)
		{
			if (message["type"].Value != "context")
			{
				return;
			}
			heardContext = message;
			heardOn = shown;
			answeredRunLater = false;
			ActiveProfile said = ActiveProfile.From(message["profile"]);
			if (said.Known)
			{
				latestProfile = said;
				latestOn = shown;
			}
			runSetupFacts = null;
			Raise(RunSetupChanged);
		}
	}
}
