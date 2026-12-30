using System;
using System.Collections.Generic;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The link's requests for E5 (docs/link.md, protocol 4): commands (the game's panels, commands and keys, with the pickers' choices for the screen now: GameCommands), runCommand (a command run with its values, answered with its result's words or refused with them), pressKey (a key's panel opened or its command run) and show panel (a panel dropped down in the game, its search filled); a game of an older protocol gets none of them (GameLink.Needs: oldGame).</summary>
	public sealed partial class GameLink
	{
		/// <summary>Asks the game for its panels, commands and keys as they are now (GameCommands.From reads the answer).</summary>
		public int Commands(Action<GameReply> answered)
		{
			return Send("commands", null, answered);
		}

		/// <summary>Asks the game to run a command (its id) with values by parameter name (missing ones its defaults); the answer gives result (its words), cheat and the session's cheated, or commandRefused with the game's words.</summary>
		public int RunCommand(string command, IReadOnlyDictionary<string, JSONNode> values, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["command"] = command ?? "";
			JSONObject args = new JSONObject();
			foreach (KeyValuePair<string, JSONNode> value in values ?? new Dictionary<string, JSONNode>())
			{
				args[value.Key] = value.Value;
			}
			fields["args"] = args;
			return Send("runCommand", fields, answered);
		}

		/// <summary>Asks the game to do what a key does (its id, mod.key): open its panel, or run its command.</summary>
		public int PressKey(string key, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["key"] = key ?? "";
			return Send("pressKey", fields, answered);
		}

		/// <summary>Asks the game to drop a panel down (its id), its search box filled with search when given; the answer gives rows (the words of the rows it draws).</summary>
		public int ShowPanel(string panel, string search, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["what"] = "panel";
			fields["panel"] = panel ?? "";
			if (!string.IsNullOrEmpty(search))
			{
				fields["search"] = search;
			}
			return Send("show", fields, answered);
		}
	}
}
