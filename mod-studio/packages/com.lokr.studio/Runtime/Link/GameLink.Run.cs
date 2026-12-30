using System;
using System.Collections.Generic;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The changes the run request makes to the test profile's run, as its do names them.</summary>
	public static class RunChanges
	{
		/// <summary>Sets the gold.</summary>
		public const string SetGold = "setGold";

		/// <summary>Sets the gems.</summary>
		public const string SetGems = "setGems";

		/// <summary>Sets the food.</summary>
		public const string SetFood = "setFood";

		/// <summary>Sets the fame.</summary>
		public const string SetFame = "setFame";

		/// <summary>Adds an item.</summary>
		public const string AddItem = "addItem";

		/// <summary>Takes an item away.</summary>
		public const string RemoveItem = "removeItem";

		/// <summary>Sets a party hero's level.</summary>
		public const string SetLevel = "setLevel";

		/// <summary>Gives a party hero XP.</summary>
		public const string AddXp = "addXp";

		/// <summary>Sets the party's heroes.</summary>
		public const string SetParty = "setParty";

		/// <summary>Adds a hero to the run.</summary>
		public const string Recruit = "recruit";

		/// <summary>The four amounts the run sets, in the order the program shows them.</summary>
		public static readonly IReadOnlyList<string> Amounts = new[] { SetGold, SetGems, SetFood, SetFame };
	}

	/// <summary>What unlock opens or locks on the test profile, as its what names it.</summary>
	public static class UnlockKinds
	{
		/// <summary>A hero of the roster.</summary>
		public const string Hero = "hero";

		/// <summary>An adventure of the atlas.</summary>
		public const string Adventure = "adventure";

		/// <summary>An achievement.</summary>
		public const string Achievement = "achievement";
	}

	/// <summary>A snapshot of a test profile's run, as snapshot list names it: its name and when it was taken (the game's words, or null).</summary>
	public sealed class RunSnapshot
	{
		/// <summary>Its name.</summary>
		public string Name { get; private set; }

		/// <summary>When it was taken, as the game wrote it, or null.</summary>
		public string Taken { get; private set; }

		/// <summary>The snapshots a list names (each a name, or an object with its name and when it was taken), in its order.</summary>
		public static IReadOnlyList<RunSnapshot> ListFrom(JSONNode snapshots)
		{
			List<RunSnapshot> list = new List<RunSnapshot>();
			if (snapshots == null || !snapshots.IsArray)
			{
				return list;
			}
			foreach (JSONNode entry in snapshots.Children)
			{
				string name = entry.IsObject ? GameState.Text(entry["name"]) : GameState.Text(entry);
				if (name != null)
				{
					list.Add(new RunSnapshot { Name = name, Taken = entry.IsObject ? GameState.Text(entry["taken"]) : null });
				}
			}
			return list;
		}
	}

	/// <summary>The game's answer to snapshot list: ok or why (Reply) and the active test profile's snapshots.</summary>
	public sealed class SnapshotsAnswer
	{
		/// <summary>The answer as it came.</summary>
		public GameReply Reply { get; private set; }

		/// <summary>Whether the game answered with its list.</summary>
		public bool Ok => Reply.Ok;

		/// <summary>The snapshots, in the game's order.</summary>
		public IReadOnlyList<RunSnapshot> Snapshots { get; private set; } = new RunSnapshot[0];

		/// <summary>The typed answer of a snapshot list reply.</summary>
		public static SnapshotsAnswer From(GameReply reply)
		{
			return new SnapshotsAnswer { Reply = reply, Snapshots = reply.Ok ? RunSnapshot.ListFrom(reply["snapshots"]) : new RunSnapshot[0] };
		}
	}

	/// <summary>The link's run setup requests on a test profile (GAME-LINK-PROTOCOL phase 2, batch 2): run (gold, gems, food, fame, items, hero levels and XP, the party, recruits), unlock (heroes, adventures, achievements) and snapshot (take, restore, list); the run a run or restore answer gives is kept for RunSetup, and saved false in an answer means the game saves it at its next save.</summary>
	public sealed partial class GameLink
	{
		/// <summary>The run request's type.</summary>
		public const string RunRequest = "run";

		/// <summary>The unlock request's type.</summary>
		public const string UnlockRequest = "unlock";

		/// <summary>The snapshot request's type.</summary>
		public const string SnapshotRequest = "snapshot";

		/// <summary>Asks the game to set one of the run's amounts (RunChanges.SetGold, SetGems, SetFood or SetFame) to a value.</summary>
		public int SetRunAmount(string change, int value, Action<GameReply> answered)
		{
			JSONObject fields = Change(change);
			fields["value"] = value;
			return Send(RunRequest, fields, Ran(answered));
		}

		/// <summary>Asks the game to add an item to the run (run do: addItem).</summary>
		public int AddRunItem(string item, Action<GameReply> answered)
		{
			JSONObject fields = Change(RunChanges.AddItem);
			fields["item"] = item ?? "";
			return Send(RunRequest, fields, Ran(answered));
		}

		/// <summary>Asks the game to take an item away from the run (run do: removeItem).</summary>
		public int RemoveRunItem(string item, Action<GameReply> answered)
		{
			JSONObject fields = Change(RunChanges.RemoveItem);
			fields["item"] = item ?? "";
			return Send(RunRequest, fields, Ran(answered));
		}

		/// <summary>Asks the game to set a party hero's level in the run (run do: setLevel).</summary>
		public int SetHeroLevel(string hero, int level, Action<GameReply> answered)
		{
			JSONObject fields = Change(RunChanges.SetLevel);
			fields["hero"] = hero ?? "";
			fields["level"] = level;
			return Send(RunRequest, fields, Ran(answered));
		}

		/// <summary>Asks the game to give a party hero XP in the run (run do: addXp).</summary>
		public int AddHeroXp(string hero, int xp, Action<GameReply> answered)
		{
			JSONObject fields = Change(RunChanges.AddXp);
			fields["hero"] = hero ?? "";
			fields["value"] = xp;
			return Send(RunRequest, fields, Ran(answered));
		}

		/// <summary>Asks the game to make these heroes (roster ids) the run's party (run do: setParty).</summary>
		public int SetRunParty(IEnumerable<string> party, Action<GameReply> answered)
		{
			JSONObject fields = Change(RunChanges.SetParty);
			fields["party"] = List(party ?? new string[0]);
			return Send(RunRequest, fields, Ran(answered));
		}

		/// <summary>Asks the game to add a hero to the run, as the map's recruit does (run do: recruit).</summary>
		public int RecruitHero(string hero, Action<GameReply> answered)
		{
			JSONObject fields = Change(RunChanges.Recruit);
			fields["hero"] = hero ?? "";
			return Send(RunRequest, fields, Ran(answered));
		}

		/// <summary>Asks the game to unlock (on) or lock a hero, an adventure or an achievement (UnlockKinds) on the test profile (unlock): the thing named by its kind's field (hero, adventure, achievement), as a request's "id" is the link's own number.</summary>
		public int Unlock(string what, string id, bool on, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["what"] = what ?? "";
			fields[string.IsNullOrEmpty(what) ? UnlockKinds.Hero : what] = id ?? "";
			fields["on"] = on;
			return Send(UnlockRequest, fields, answered);
		}

		/// <summary>Asks the game to keep the test profile's run as it is now under a name (snapshot do: take).</summary>
		public int TakeSnapshot(string name, Action<GameReply> answered)
		{
			return Send(SnapshotRequest, Snapshot("take", name), answered);
		}

		/// <summary>Asks the game to put the test profile's run back as a snapshot kept it (snapshot do: restore).</summary>
		public int RestoreSnapshot(string name, Action<GameReply> answered)
		{
			return Send(SnapshotRequest, Snapshot("restore", name), Ran(answered));
		}

		/// <summary>Asks the game for the test profile's snapshots (snapshot do: list).</summary>
		public int ListSnapshots(Action<SnapshotsAnswer> answered)
		{
			return Send(SnapshotRequest, Snapshot("list", null), reply => answered?.Invoke(SnapshotsAnswer.From(reply)));
		}

		/// <summary>A run request's fields with its do.</summary>
		private static JSONObject Change(string change)
		{
			JSONObject fields = new JSONObject();
			fields["do"] = change ?? "";
			return fields;
		}

		/// <summary>A snapshot request's fields: its do, and its name when given.</summary>
		private static JSONObject Snapshot(string what, string name)
		{
			JSONObject fields = new JSONObject();
			fields["do"] = what;
			if (name != null)
			{
				fields["name"] = name;
			}
			return fields;
		}
	}
}
