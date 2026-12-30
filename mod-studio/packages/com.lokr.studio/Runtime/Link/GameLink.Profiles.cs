using System;
using System.Collections.Generic;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The kinds of profile the game can be on, as the link's profile request and the context's profile name them.</summary>
	public static class ProfileKinds
	{
		/// <summary>The player's own profile and its three save slots, which no control changes.</summary>
		public const string Game = "game";

		/// <summary>The throwaway test profile, wiped each time it is used.</summary>
		public const string Throwaway = "throwaway";

		/// <summary>A named test profile kept between sessions.</summary>
		public const string Saved = "saved";
	}

	/// <summary>A test profile the game keeps apart from its own (a profile list answer's entry): its name, its kind (throwaway or saved) and when it was last used, as the game wrote it (or null).</summary>
	public sealed class TestProfile
	{
		/// <summary>Its name (the throwaway's as the game names it).</summary>
		public string Name { get; private set; }

		/// <summary>Its kind (ProfileKinds.Throwaway or Saved).</summary>
		public string Kind { get; private set; }

		/// <summary>When it was last used, as the game wrote it, or null when never.</summary>
		public string LastUsed { get; private set; }

		/// <summary>Whether it is the throwaway one.</summary>
		public bool Throwaway => Kind == ProfileKinds.Throwaway;

		/// <summary>The profiles a profile list answer names, in its order (entries without a name left out).</summary>
		public static IReadOnlyList<TestProfile> ListFrom(JSONNode profiles)
		{
			List<TestProfile> list = new List<TestProfile>();
			if (profiles == null || !profiles.IsArray)
			{
				return list;
			}
			foreach (JSONNode entry in profiles.Children)
			{
				string name = GameState.Text(entry["name"]);
				string kind = GameState.Text(entry["kind"]) ?? ProfileKinds.Saved;
				if (name == null && kind != ProfileKinds.Throwaway)
				{
					continue;
				}
				list.Add(new TestProfile { Name = name ?? ProfileKinds.Throwaway, Kind = kind, LastUsed = GameState.Text(entry["lastUsed"]) });
			}
			return list;
		}
	}

	/// <summary>Which profile the game is on: its kind (ProfileKinds) and a saved one's name; Unknown while the game hasn't said.</summary>
	public sealed class ActiveProfile
	{
		/// <summary>Not told yet.</summary>
		public static readonly ActiveProfile Unknown = new ActiveProfile(null, null);

		/// <summary>The player's own profile.</summary>
		public static readonly ActiveProfile GameOwn = new ActiveProfile(ProfileKinds.Game, null);

		/// <summary>A profile of a kind and, for a saved one, a name.</summary>
		public ActiveProfile(string kind, string name)
		{
			Kind = kind;
			Name = kind == ProfileKinds.Saved ? name : null;
		}

		/// <summary>Its kind (ProfileKinds), or null when not told.</summary>
		public string Kind { get; }

		/// <summary>A saved one's name, else null.</summary>
		public string Name { get; }

		/// <summary>Whether the game said which profile it is on.</summary>
		public bool Known => Kind != null;

		/// <summary>Whether it is a test profile (the throwaway or a saved one), where Go to and Run work.</summary>
		public bool IsTest => Kind == ProfileKinds.Throwaway || Kind == ProfileKinds.Saved;

		/// <summary>Whether it is the saved test profile of this name.</summary>
		public bool IsSaved(string name)
		{
			return Kind == ProfileKinds.Saved && string.Equals(Name, name, StringComparison.Ordinal);
		}

		/// <summary>The profile a JSON object ({"kind", "name"}) names, or Unknown for anything else.</summary>
		public static ActiveProfile From(JSONNode node)
		{
			if (node == null || !node.IsObject)
			{
				return Unknown;
			}
			string kind = GameState.Text(node["kind"]);
			return kind == null ? Unknown : new ActiveProfile(kind, GameState.Text(node["name"]));
		}

		/// <summary>Whether another names the same profile.</summary>
		public bool Same(ActiveProfile other)
		{
			return other != null && Kind == other.Kind && Name == other.Name;
		}
	}

	/// <summary>The game's answer to profile list: ok or why (Reply), the test profiles it keeps and which profile it is on.</summary>
	public sealed class ProfilesAnswer
	{
		/// <summary>The answer as it came.</summary>
		public GameReply Reply { get; private set; }

		/// <summary>Whether the game answered with its list.</summary>
		public bool Ok => Reply.Ok;

		/// <summary>Whether the game answered (false when the link answered for it).</summary>
		public bool FromGame => Reply.FromGame;

		/// <summary>The test profiles, in the game's order.</summary>
		public IReadOnlyList<TestProfile> Profiles { get; private set; } = new TestProfile[0];

		/// <summary>The profile the game is on (Unknown when the answer didn't say).</summary>
		public ActiveProfile Active { get; private set; } = ActiveProfile.Unknown;

		/// <summary>The typed answer of a profile list reply.</summary>
		public static ProfilesAnswer From(GameReply reply)
		{
			ProfilesAnswer answer = new ProfilesAnswer { Reply = reply };
			if (reply.Ok)
			{
				answer.Profiles = TestProfile.ListFrom(reply["profiles"]);
				answer.Active = ActiveProfile.From(reply["active"]);
			}
			return answer;
		}
	}

	/// <summary>The link's profile requests (GAME-LINK-PROTOCOL phase 2: test profiles kept apart from the game's own profile and three slots): list them, use the throwaway (fresh) or a saved one (made if new), go back to the player's own, delete and copy a saved one.</summary>
	public sealed partial class GameLink
	{
		/// <summary>The request's type.</summary>
		public const string ProfileRequest = "profile";

		/// <summary>Asks the game for its test profiles and which profile it is on (do: list); the profile it says it is on is kept as the latest said (RunSetup).</summary>
		public int ListProfiles(Action<ProfilesAnswer> answered)
		{
			return Send(ProfileRequest, ProfileFields("list"), reply =>
			{
				ProfilesAnswer answer = ProfilesAnswer.From(reply);
				if (answer.Ok && answer.Active.Known)
				{
					Listed(answer.Active);
				}
				answered?.Invoke(answer);
			});
		}

		/// <summary>Asks the game to use the throwaway test profile, wiped fresh (do: use, kind: throwaway).</summary>
		public int UseThrowawayProfile(Action<GameReply> answered)
		{
			JSONObject fields = ProfileFields("use");
			fields["kind"] = ProfileKinds.Throwaway;
			return Send(ProfileRequest, fields, Switched(new ActiveProfile(ProfileKinds.Throwaway, null), answered));
		}

		/// <summary>Asks the game to use the saved test profile of a name, made when it is new (do: use, kind: saved, name).</summary>
		public int UseSavedProfile(string name, Action<GameReply> answered)
		{
			JSONObject fields = ProfileFields("use");
			fields["kind"] = ProfileKinds.Saved;
			fields["name"] = name ?? "";
			return Send(ProfileRequest, fields, Switched(new ActiveProfile(ProfileKinds.Saved, name), answered));
		}

		/// <summary>Asks the game to go back to the player's own profile, read from disk again (do: game).</summary>
		public int UseGameProfile(Action<GameReply> answered)
		{
			return Send(ProfileRequest, ProfileFields("game"), Switched(ActiveProfile.GameOwn, answered));
		}

		/// <summary>Asks the game to delete the saved test profile of a name (do: delete, name).</summary>
		public int DeleteProfile(string name, Action<GameReply> answered)
		{
			JSONObject fields = ProfileFields("delete");
			fields["name"] = name ?? "";
			return Send(ProfileRequest, fields, Told(answered));
		}

		/// <summary>Asks the game to make a saved test profile of a name as a copy of another (do: copy, from, name), or of one of the player's own save slots, only read (from: game, slot 1 to 3; 0: the slot in use).</summary>
		public int CopyProfile(string from, string name, Action<GameReply> answered, int slot = 0)
		{
			JSONObject fields = ProfileFields("copy");
			fields["from"] = from ?? "";
			fields["name"] = name ?? "";
			if (from == ProfileKinds.Game && slot > 0)
			{
				fields["slot"] = slot;
			}
			return Send(ProfileRequest, fields, Told(answered));
		}

		/// <summary>A profile request's callback: the profile its answer says is in use (active) kept, then answered called.</summary>
		private Action<GameReply> Told(Action<GameReply> answered)
		{
			return reply =>
			{
				if (reply.Ok && reply["active"].IsObject)
				{
					ActiveProfile said = ActiveProfile.From(reply["active"]);
					if (said.Known)
					{
						Listed(said);
					}
				}
				answered?.Invoke(reply);
			};
		}

		/// <summary>A profile request's fields with its do.</summary>
		private static JSONObject ProfileFields(string what)
		{
			JSONObject fields = new JSONObject();
			fields["do"] = what;
			return fields;
		}

		/// <summary>A switch's callback: once the game did it, the profile it is on now (its answer's active, else the one asked for) is kept (the context then says so too), the last run answered forgotten, and the test controls told.</summary>
		private Action<GameReply> Switched(ActiveProfile now, Action<GameReply> answered)
		{
			return reply =>
			{
				if (reply.Ok)
				{
					ActiveProfile said = ActiveProfile.From(reply["active"]);
					ForgetRun();
					Listed(said.Known ? said : now);
				}
				answered?.Invoke(reply);
			};
		}

		/// <summary>Keeps the profile the game said it is on, for this connection, and tells the test controls when it changed.</summary>
		private void Listed(ActiveProfile active)
		{
			bool changed = latestOn != shown || !latestProfile.Same(active);
			latestProfile = active;
			latestOn = shown;
			if (changed)
			{
				runSetupFacts = null;
				Raise(RunSetupChanged);
			}
		}
	}
}
