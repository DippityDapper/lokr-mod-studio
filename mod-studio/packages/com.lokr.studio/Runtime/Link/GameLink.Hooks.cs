using System;
using System.Collections.Generic;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The link's requests for B10 (docs/link.md, protocol 3, and the hooks of protocol 2): tavern (a test profile's run whose start node is a recruit quest, a hero drawn first), level (a fight unit's level changed in place), show options (the options window, its Mods tab), hooks (what the mods registered), setOption and pressButton; a game of an older protocol gets none of protocol 3's (GameLink.Needs: oldGame).</summary>
	public sealed partial class GameLink
	{
		/// <summary>The quest a tavern request plays unless told another: the forest's tavern.</summary>
		public const string TavernQuest = "TavernNew";

		/// <summary>Asks the game for Meet it in a tavern: a new seeded run of the forest on a test profile whose start node is its tavern, the hero (its roster id, or a unit id of it) drawn first among the recruits; party (hero ids; null: the roster's without it) and seed (null: a new one) optional. The answer gives hero, quest, adventure, seed, party and offer (own, or trial: one made for the test).</summary>
		public int Tavern(string hero, IEnumerable<string> party, int? seed, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["hero"] = hero ?? "";
			if (party != null)
			{
				fields["party"] = List(party);
			}
			if (seed.HasValue)
			{
				fields["seed"] = seed.Value;
			}
			return Send("tavern", fields, answered);
		}

		/// <summary>Asks the game to give a fight unit (its runtime id) another level of its chain in place (1 to its levels); the answer gives level, levels, def (the unit it is now), was and waits.</summary>
		public int SetUnitLevel(string unit, int level, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["unit"] = RuntimeId(unit);
			fields["level"] = level;
			return Send("level", fields, Typed(answered));
		}

		/// <summary>Asks the game to open its options window where it is (the title's settings, the pause menu on the atlas, the map or in a fight), on its Mods tab when mods (at a mod's settings when given); the answer gives where.</summary>
		public int ShowOptions(bool mods, string mod, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["what"] = "options";
			if (mods)
			{
				fields["tab"] = "mods";
			}
			if (!string.IsNullOrEmpty(mod))
			{
				fields["mod"] = mod;
			}
			return Send("show", fields, answered);
		}

		/// <summary>Asks the game what the mods registered on the extension hooks (menu buttons by place, HUD widgets, hero panels, tooltip lines, settings with their values).</summary>
		public int Hooks(Action<GameReply> answered)
		{
			return Send("hooks", null, answered);
		}

		/// <summary>Asks the game to set a mod setting (its id, mod.key) to a value (true or false, a number, a choice's word or keys), saved as the Mods tab saves it.</summary>
		public int SetOption(string option, JSONNode value, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["option"] = option ?? "";
			fields["value"] = value ?? "";
			return Send("setOption", fields, answered);
		}

		/// <summary>Asks the game to press a menu button (its id, as hooks lists it), its action run as if pressed.</summary>
		public int PressButton(string button, Action<GameReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["button"] = button ?? "";
			return Send("pressButton", fields, answered);
		}
	}
}
