using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>Where goto takes the game, as the request names it.</summary>
	public static class GoToPlaces
	{
		/// <summary>The title screen.</summary>
		public const string Title = "title";

		/// <summary>The atlas, on the test profile.</summary>
		public const string Atlas = "atlas";

		/// <summary>A new seeded run of an adventure.</summary>
		public const string Adventure = "adventure";

		/// <summary>A node of the run's map.</summary>
		public const string Node = "node";
	}

	/// <summary>An adventure's difficulties, as goto names them (the game's AdventureDifficulty, in lower case).</summary>
	public static class Difficulties
	{
		/// <summary>The game's usual difficulty.</summary>
		public const string Normal = "normal";

		/// <summary>The easier one.</summary>
		public const string Easy = "easy";
	}

	/// <summary>The game's answer to screenshot: ok or why (Reply), and the PNG it wrote.</summary>
	public sealed class ScreenshotAnswer
	{
		/// <summary>The answer as it came.</summary>
		public GameReply Reply { get; private set; }

		/// <summary>Whether the game took it.</summary>
		public bool Ok => Reply.Ok && File != null;

		/// <summary>The absolute path of the PNG the game wrote, or null.</summary>
		public string File { get; private set; }

		/// <summary>The typed answer of a screenshot reply.</summary>
		public static ScreenshotAnswer From(GameReply reply)
		{
			return new ScreenshotAnswer { Reply = reply, File = reply.Ok ? GameState.Text(reply["file"]) : null };
		}
	}

	/// <summary>The link's navigation requests on a test profile (GAME-LINK-PROTOCOL phase 2, batch 2): goto (the title, the atlas, a new seeded run of an adventure, a map node), cinematic (skip the one playing, play one) and screenshot.</summary>
	public sealed partial class GameLink
	{
		/// <summary>The goto request's type.</summary>
		public const string GoToRequest = "goto";

		/// <summary>The cinematic request's type.</summary>
		public const string CinematicRequest = "cinematic";

		/// <summary>The screenshot request's type.</summary>
		public const string ScreenshotRequest = "screenshot";

		/// <summary>Asks the game to go to its title screen (goto where: title).</summary>
		public int GoToTitle(Action<GameReply> answered)
		{
			return Send(GoToRequest, Where(GoToPlaces.Title), answered);
		}

		/// <summary>Asks the game to go to the atlas (goto where: atlas).</summary>
		public int GoToAtlas(Action<GameReply> answered)
		{
			return Send(GoToRequest, Where(GoToPlaces.Atlas), answered);
		}

		/// <summary>Asks the game for a new run of an adventure at a difficulty (Difficulties), with a seed (null: the game picks one) and a party of roster heroes (null or none: the profile's own) (goto where: adventure); it answers with the seed used.</summary>
		public int StartAdventure(string adventure, int? seed, string difficulty, Action<GameReply> answered, IEnumerable<string> party = null)
		{
			JSONObject fields = Where(GoToPlaces.Adventure);
			fields["adventure"] = adventure ?? "";
			if (seed.HasValue)
			{
				fields["seed"] = seed.Value;
			}
			if (!string.IsNullOrEmpty(difficulty))
			{
				fields["difficulty"] = difficulty;
			}
			List<string> heroes = party?.Where(h => !string.IsNullOrEmpty(h)).ToList();
			if (heroes != null && heroes.Count > 0)
			{
				fields["party"] = List(heroes);
			}
			return Send(GoToRequest, fields, reply =>
			{
				if (reply.Ok)
				{
					ForgetRun();
				}
				answered?.Invoke(reply);
			});
		}

		/// <summary>Asks the game to jump the run to a node of its map, while the map waits for the player (goto where: node).</summary>
		public int JumpToNode(string node, Action<GameReply> answered)
		{
			JSONObject fields = Where(GoToPlaces.Node);
			fields["node"] = node ?? "";
			return Send(GoToRequest, fields, answered);
		}

		/// <summary>Asks the game to skip the fight cinematic or the comic playing (cinematic do: skip); it answers what it skipped (skipped: fight or comic).</summary>
		public int SkipCutscene(Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["do"] = "skip";
			return Send(CinematicRequest, fields, answered);
		}

		/// <summary>Asks the game to play a quest's cutscenes on the map's node the party is on (cinematic do: play), the quest named by the quest field, as a request's "id" is the link's own number.</summary>
		public int PlayCutscene(string quest, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["do"] = "play";
			fields["quest"] = quest ?? "";
			return Send(CinematicRequest, fields, answered);
		}

		/// <summary>Asks the game for a picture of its screen of a size, which it writes as a PNG (screenshot).</summary>
		public int Screenshot(int width, int height, Action<ScreenshotAnswer> answered)
		{
			JSONObject fields = new JSONObject();
			fields["width"] = width;
			fields["height"] = height;
			return Send(ScreenshotRequest, fields, reply => answered?.Invoke(ScreenshotAnswer.From(reply)));
		}

		/// <summary>A seed as typed: null when empty (the game picks one), the number when it is one, else false.</summary>
		public static bool TrySeed(string typed, out int? seed)
		{
			seed = null;
			string trimmed = (typed ?? "").Trim();
			if (trimmed.Length == 0)
			{
				return true;
			}
			if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
			{
				seed = number;
				return true;
			}
			return false;
		}

		/// <summary>A goto request's fields with its where.</summary>
		private static JSONObject Where(string where)
		{
			JSONObject fields = new JSONObject();
			fields["where"] = where;
			return fields;
		}
	}
}
