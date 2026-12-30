using System;
using System.Collections.Generic;
using System.Text;

namespace Lokr.Studio.Art
{
	/// <summary>Turns the names artists give files, scenes and groups (walk, Idle, hurt, Attack 2) into the animation names the game plays.</summary>
	public static class ArtAnimationNames
	{
		/// <summary>The animations the game's unit views play (as the game's flipbook loader lists them).</summary>
		public static readonly string[] Played = { "Stand", "StandStatic", "Vanilla", "Idle", "Portrait", "PortraitMap", "PortraitInitiative", "PortraitTurn", "Walk", "Run", "Attack", "Attack0", "Attack45", "Attack90", "Attack270", "Attack315", "SpecialAttack", "SpecialAttack0", "SpecialAttack45", "SpecialAttack90", "SpecialAttack270", "SpecialAttack315", "SpellCastA", "SpellCastB", "SpellCastC", "SpellCastD", "TakeDamage", "Death", "Death02", "Dodge", "Speak", "Angry", "Crippled", "Victory", "Frozen", "Fear", "Spawn", "TeleportIn", "TeleportOut", "Enraged", "Activate" };

		/// <summary>The animations the game's unit views loop (as the game's flipbook loader lists them); the rest play once.</summary>
		public static readonly string[] Looping = { "Stand", "Idle", "Walk", "Run", "Angry", "Crippled", "Victory", "Frozen", "Fear", "Vanilla", "StandStatic", "Portrait", "PortraitMap", "PortraitInitiative", "PortraitTurn" };

		/// <summary>Everyday names for the game's animations (the kit's list, plus idle as Stand: the one every flipbook needs, and the names the program shows: Cast 2 to 4 for SpellCastB to D, Fidget for Idle).</summary>
		static readonly Dictionary<string, string> Friendly = new Dictionary<string, string>
		{
			{ "idle", "Stand" }, { "standing", "Stand" }, { "breathe", "Stand" }, { "breathing", "Stand" },
			{ "walking", "Walk" }, { "walkcycle", "Walk" }, { "move", "Walk" }, { "moving", "Walk" },
			{ "running", "Run" }, { "sprint", "Run" },
			{ "attacking", "Attack" }, { "attack1", "Attack" }, { "attacka", "Attack" }, { "melee", "Attack" }, { "slash", "Attack" }, { "strike", "Attack" },
			{ "attack2", "SpecialAttack" }, { "attackb", "SpecialAttack" }, { "special", "SpecialAttack" },
			{ "hurt", "TakeDamage" }, { "hit", "TakeDamage" }, { "gethit", "TakeDamage" }, { "takehit", "TakeDamage" }, { "damage", "TakeDamage" }, { "damaged", "TakeDamage" }, { "pain", "TakeDamage" },
			{ "die", "Death" }, { "dead", "Death" }, { "dying", "Death" }, { "defeat", "Death" }, { "defeated", "Death" },
			{ "cast", "SpellCastA" }, { "casting", "SpellCastA" }, { "spell", "SpellCastA" }, { "spellcast", "SpellCastA" }, { "magic", "SpellCastA" },
			{ "cast1", "SpellCastA" }, { "cast2", "SpellCastB" }, { "cast3", "SpellCastC" }, { "cast4", "SpellCastD" }, { "fidget", "Idle" },
			{ "win", "Victory" }, { "celebrate", "Victory" }, { "cheer", "Victory" },
			{ "evade", "Dodge" }, { "talk", "Speak" }, { "talking", "Speak" }, { "appear", "Spawn" }, { "intro", "Spawn" }
		};

		/// <summary>The game's name for an animation an artist named, whether the game's unit views play it, and whether the artist's name was an everyday one (idle, hurt) rather than the game's own; an unknown name is kept, tidied, for abilities that name it.</summary>
		public static string GameName(string artistName, out bool played, out bool alias)
		{
			string key = Key(artistName);
			string friendly;
			alias = false;
			if (Friendly.TryGetValue(key, out friendly))
			{
				played = true;
				alias = true;
				return friendly;
			}
			foreach (string p in Played)
			{
				if (Key(p) == key)
				{
					played = true;
					return p;
				}
			}
			played = false;
			return Tidy(artistName);
		}

		/// <summary>An artist's name as the game plays an animation of its own: its letters and digits, each word's first letter a capital ("big swing" is BigSwing), Stand when it has none.</summary>
		public static string Tidy(string artistName)
		{
			StringBuilder sb = new StringBuilder();
			bool up = true;
			foreach (char c in artistName ?? "")
			{
				if (!char.IsLetterOrDigit(c))
				{
					up = true;
					continue;
				}
				sb.Append(up ? char.ToUpperInvariant(c) : c);
				up = false;
			}
			return sb.Length > 0 ? sb.ToString() : "Stand";
		}

		/// <summary>The game's animation a name is, read as people read it (any case, spaces and marks: "spell cast a" is SpellCastA), or null when it is none of Played.</summary>
		public static string PlayedName(string name)
		{
			string key = Key(name);
			foreach (string p in Played)
				if (Key(p) == key)
					return p;
			return null;
		}

		/// <summary>The game's name for an animation an artist named.</summary>
		public static string GameName(string artistName)
		{
			bool played, alias;
			return GameName(artistName, out played, out alias);
		}

		/// <summary>Whether a name (a file's, a folder's) is an animation's, by the game's name or an everyday one, rather than a character's.</summary>
		public static bool IsAnimation(string name)
		{
			bool played, alias;
			GameName(name, out played, out alias);
			return played;
		}

		/// <summary>Whether the game loops an animation of this game name (Stand, Walk...) rather than playing it once (Attack, Death...).</summary>
		public static bool IsLooped(string gameName)
		{
			return Array.IndexOf(Looping, gameName) >= 0;
		}

		/// <summary>A new animation named as the artist named it: its game name, whether the game plays it and whether the name was an everyday one.</summary>
		public static ArtAnimation Named(string artistName)
		{
			bool played, alias;
			string name = GameName(artistName, out played, out alias);
			return new ArtAnimation { Name = name, ArtistName = artistName ?? "", Played = played, Alias = alias };
		}

		/// <summary>A name compared as people read it: letters and digits only, any case.</summary>
		public static string Key(string name)
		{
			StringBuilder sb = new StringBuilder();
			foreach (char c in name ?? "")
				if (char.IsLetterOrDigit(c))
					sb.Append(char.ToLowerInvariant(c));
			return sb.ToString();
		}
	}
}
