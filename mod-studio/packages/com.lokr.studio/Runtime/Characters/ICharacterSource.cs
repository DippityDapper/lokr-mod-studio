using System.Collections.Generic;

namespace Lokr.Studio.Characters
{
	/// <summary>What the characters module asks of the game's content (the Content module implements it on the game's loaded content; tests on the game's files): its units as their files write them, its heroes and enemies, its abilities, its text and the animations its bodies play.</summary>
	public interface ICharacterSource
	{
		/// <summary>The game's unit of this id as its file writes it (CharacterUnits.Read: its own fields, and the parent, next level and level its file implies), or null when the game has none.</summary>
		CharacterUnit Unit(string unitId);

		/// <summary>Every unit id the game has, in its files' order.</summary>
		IReadOnlyList<string> UnitIds { get; }

		/// <summary>Whether a game hero has this unique id (the roster and saves know a hero by it).</summary>
		bool HasUniqueId(string uniqueId);

		/// <summary>The game's heroes on its roster, each by its first level's unit id, legends first, as the roster orders them.</summary>
		IReadOnlyList<string> Heroes { get; }

		/// <summary>The game's enemies (units its encounters fight), each by its unit id; empty when not known.</summary>
		IReadOnlyList<string> Enemies { get; }

		/// <summary>An ability's behaviour flags as its file writes them ("MELEE", "UNIT_TARGET | PASSIVE"; "" when it states none), or null when the game has no ability of that id.</summary>
		string AbilityBehavior(string abilityId);

		/// <summary>The game's text of a key in a language (en, de, ... as a mod's strings files are named), or null.</summary>
		string Text(string key, string language);

		/// <summary>A game ability as its file writes it, or null when the game has none of that id.</summary>
		Ironhide.IronJSON.JSONNode AbilityJson(string abilityId);

		/// <summary>A modifier one of the game's abilities defines, by name (ApplyModifier finds it so), or null.</summary>
		Ironhide.IronJSON.JSONNode ModifierJson(string name);

		/// <summary>The animations a game body plays (a unit view's Model drawn with the rig MetaExo names), or null when not known.</summary>
		IReadOnlyCollection<string> Animations(string model, string metaExo);

		/// <summary>A game hero's roster entry by its unique id as its file writes it ("legend", "locked", "unlockAchievement", "recruit"), or null.</summary>
		Ironhide.IronJSON.JSONNode Roster(string uniqueId);
	}
}
