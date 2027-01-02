using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Localization;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Names for the game's things, in the game's own words, for the program's words about the running game; each gives null when it has no name (the id then shows as the game gave it).</summary>
	public interface IGameNames
	{
		/// <summary>The game's text of one of its text keys, or null.</summary>
		string Text(string key);

		/// <summary>A unit's name by its unit id, or null.</summary>
		string Unit(string def);

		/// <summary>A hero's name by its hero id (the roster's: the unit's unique id), or null.</summary>
		string Hero(string hero);

		/// <summary>An ability's name by its id, or null.</summary>
		string Ability(string ability);

		/// <summary>An encounter's name by its id, or null.</summary>
		string Encounter(string encounter);

		/// <summary>An adventure's name by its id, or null.</summary>
		string Adventure(string adventure);

		/// <summary>A status's name by its id, or null.</summary>
		string Status(string status);
	}

	/// <summary>The names the program's words about the running game use (Source: by default the base game's content when the program has read it; set another for tests or a fuller catalogue): a thing's name the game sent (words as they are, a text key looked up), else its name by id, else its id.</summary>
	public static class GameNames
	{
		private static readonly Regex TextKey = new Regex("^[A-Z0-9]+(_[A-Za-z0-9]+)+_?$|^[A-Z][A-Z0-9]+$");

		private static readonly Regex UnitNameKey = new Regex("^UNIT_(.+)_NAME_[0-9]*$");

		/// <summary>Where names come from.</summary>
		public static IGameNames Source { get; set; } = new ContentGameNames();

		/// <summary>Whether a name the game sent is one of its text keys (UNIT_GERALD_NAME_, MINION_FEMALE_KNIGHT, or a mod unit's one-word name key, WALT) rather than words.</summary>
		public static bool IsTextKey(string name)
		{
			return !string.IsNullOrEmpty(name) && TextKey.IsMatch(name);
		}

		/// <summary>What a name the game sent says: its words, a text key's text (null when it has none), or the words a unit's name key wraps (UNIT_Bog Troll_NAME_, a mod's name written as words).</summary>
		public static string Given(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return null;
			}
			if (IsTextKey(name))
			{
				return Safe(() => Source?.Text(name));
			}
			Match wrapped = UnitNameKey.Match(name);
			return wrapped.Success ? wrapped.Groups[1].Value : name;
		}

		/// <summary>Forgets the names looked up (a mod's names may have changed).</summary>
		public static void Forget()
		{
			(Source as ContentGameNames)?.Forget();
		}

		/// <summary>A fight's unit by name: the name the game sent, else its unit id's name, else its unit id, else its runtime id.</summary>
		public static string Of(FightUnit unit)
		{
			if (unit == null)
			{
				return "";
			}
			return Given(unit.Name) ?? Unit(unit.Def, null) ?? unit.Def ?? unit.Unit ?? "";
		}

		/// <summary>A unit by its unit id: the name given, else its name, else null.</summary>
		public static string Unit(string def, string given)
		{
			return Given(given) ?? (def == null ? null : Safe(() => Source?.Unit(def)));
		}

		/// <summary>A hero by its hero id (the roster's): its name, else null.</summary>
		public static string HeroById(string hero)
		{
			return hero == null ? null : Safe(() => Source?.Hero(hero));
		}

		/// <summary>A hero the game named: the name it sent, else the hero's name, else its id.</summary>
		public static string Hero(GameThing hero)
		{
			if (hero == null)
			{
				return "";
			}
			return Given(hero.Name) ?? Safe(() => Source?.Hero(hero.Id)) ?? Safe(() => Source?.Unit(hero.Id)) ?? hero.Id;
		}

		/// <summary>An ability by id: its name, else its id.</summary>
		public static string Ability(string ability)
		{
			return ability == null ? "" : Safe(() => Source?.Ability(ability)) ?? ability;
		}

		/// <summary>An encounter by id: its name, else its id made readable (EncounterWords.Readable: "combat_caveWolves" is "Cave Wolves").</summary>
		public static string Encounter(string encounter)
		{
			return encounter == null ? "" : Safe(() => Source?.Encounter(encounter)) ?? EncounterWords.Readable(encounter);
		}

		/// <summary>An adventure the game named: the name it sent, else its name, else its id.</summary>
		public static string Adventure(GameThing adventure)
		{
			if (adventure == null)
			{
				return "";
			}
			return Given(adventure.Name) ?? Safe(() => Source?.Adventure(adventure.Id)) ?? adventure.Id;
		}

		/// <summary>An adventure by id: its name, else its id.</summary>
		public static string AdventureById(string adventure)
		{
			return string.IsNullOrEmpty(adventure) ? "" : Safe(() => Source?.Adventure(adventure)) ?? adventure;
		}

		/// <summary>An atlas by id: its name as the content has it (ATLAS_NAME_id), else its id.</summary>
		public static string Atlas(string atlas)
		{
			return string.IsNullOrEmpty(atlas) ? "" : Safe(() => Source?.Text(Ironhide.Legends.Model.Metagame.Adventures.AtlasConfig.NameKeyOf(atlas))) ?? atlas;
		}

		/// <summary>A status by id: its name (the game's, or its mod's), else its id made readable ("modifier_dodge_trait" is "dodge trait").</summary>
		public static string Status(string status)
		{
			return status == null ? "" : Named(status) ?? ReadableStatus(status);
		}

		/// <summary>A status's name, the game's or its mod's, or null for one with none (a status the game keeps to itself and never shows, such as a trait's inner working).</summary>
		public static string Named(string status)
		{
			return status == null ? null : Safe(() => Source?.Status(status));
		}

		/// <summary>A status's id in words: without the modifier_ and new_ before it and _modifier after it, its parts as words ("modifier_new_bleeding" is "bleeding").</summary>
		public static string ReadableStatus(string status)
		{
			if (string.IsNullOrWhiteSpace(status))
			{
				return status ?? "";
			}
			string words = status.Trim();
			foreach (string start in new[] { "modifier_", "new_" })
			{
				if (words.StartsWith(start, StringComparison.OrdinalIgnoreCase) && words.Length > start.Length)
				{
					words = words.Substring(start.Length);
				}
			}
			if (words.EndsWith("_modifier", StringComparison.OrdinalIgnoreCase) && words.Length > "_modifier".Length)
			{
				words = words.Substring(0, words.Length - "_modifier".Length);
			}
			return EncounterWords.Spaced(words).ToLowerInvariant();
		}

		/// <summary>A name looked up, or null when the lookup failed (logged).</summary>
		private static string Safe(Func<string> lookup)
		{
			try
			{
				string name = lookup();
				return string.IsNullOrWhiteSpace(name) ? null : name;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("Studio: couldn't name a game thing: " + exception.Message);
				return null;
			}
		}
	}

	/// <summary>Names from the base game's content as the program has read it (StudioContent.Game; only once something else has read it, so the words never wait for it): units by their name key, heroes by the unit whose unique id they are, abilities by their name key, in the game's text; and units of the mods in the program's mods folder by their own name (words, or a key in the mod's text). Each looked up once until Forget.</summary>
	public sealed class ContentGameNames : IGameNames
	{
		private readonly Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> modUnits = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> modAbilities = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> modStatuses = new Dictionary<string, string>(StringComparer.Ordinal);

		private string modsFolder;

		private List<(string root, CharacterChain chain)> mods;

		/// <summary>Forgets the mods' names looked up.</summary>
		public void Forget()
		{
			modUnits.Clear();
			modAbilities.Clear();
			modStatuses.Clear();
			mods = null;
		}

		/// <summary>Whether the base game's content has been read.</summary>
		public static bool Ready => StudioContent.GameTimes != null;

		/// <summary>The game's text of a key, or null.</summary>
		public string Text(string key)
		{
			return Look("text:" + key, () => Localized(key));
		}

		/// <summary>A unit's name: the game's, else a mod's of the program's mods folder; or null.</summary>
		public string Unit(string def)
		{
			return Look("unit:" + def, () => UnityDefinitionsParser.instance.Definitions.TryGetValue(def, out UnitDefinition definition) && !string.IsNullOrEmpty(definition.name) ? Localized(TextKeys.UnitName(definition.name)) : null) ?? ModUnit(def);
		}

		/// <summary>Whether the program's mods folder is there, its mods read (once until Forget, or until the folder changes).</summary>
		private bool ModsHere()
		{
			string folder = StudioSettings.ModsFolder;
			if (string.IsNullOrEmpty(folder) || !System.IO.Directory.Exists(folder))
			{
				return false;
			}
			if (folder != modsFolder)
			{
				Forget();
				modsFolder = folder;
			}
			if (mods == null)
			{
				mods = StudioMods.In(folder).Select(m => (m.Root, new CharacterChain(CharacterUnits.InMod(m.Root), null))).ToList();
			}
			return true;
		}

		/// <summary>A unit of a mod in the program's mods folder by its own name (its Name as words, or its name key's text in the mod's strings, in the language in use else English), or null.</summary>
		private string ModUnit(string def)
		{
			if (!ModsHere())
			{
				return null;
			}
			if (modUnits.TryGetValue(def, out string named))
			{
				return named;
			}
			named = null;
			foreach ((string root, CharacterChain chain) in mods)
			{
				if (chain.Unit(def) == null)
				{
					continue;
				}
				string name = chain.FieldText(def, "Name");
				if (!string.IsNullOrWhiteSpace(name))
				{
					named = GameNames.IsTextKey(name) ? AbilityFiles.Text(root, CharacterIds.NameText(name), StudioText.Current.Code) ?? AbilityFiles.Text(root, CharacterIds.NameText(name), StudioText.English) : name;
				}
				break;
			}
			modUnits[def] = named;
			return named;
		}

		/// <summary>A hero's name (the first level of the hero whose unique id it is), or null.</summary>
		public string Hero(string hero)
		{
			return Look("hero:" + hero, () =>
			{
				List<UnitDefinition> levels = UnityDefinitionsParser.instance.Definitions.Values.Where(d => d.uniqueId == hero).ToList();
				UnitDefinition first = levels.FirstOrDefault(d => d.isHero && !levels.Any(other => other.nextLevelArchetype == d.id)) ?? levels.FirstOrDefault();
				return first == null || string.IsNullOrEmpty(first.name) ? null : Localized(TextKeys.UnitName(first.name));
			});
		}

		/// <summary>An ability's name: the game's, else a mod's of the program's mods folder (its name in the mod's text, in the language in use else English); or null.</summary>
		public string Ability(string ability)
		{
			return Look("ability:" + ability, () => AbilitiesDefinitions.instance.abilities.TryGetValue(ability, out Ability found) ? Localized("SKILL_" + (found.LocalizationId ?? found.abilityId) + "_NAME") : null) ?? ModAbility(ability);
		}

		/// <summary>An ability of a mod in the program's mods folder by its name in the mod's text (in the language in use, else English), or null.</summary>
		private string ModAbility(string ability)
		{
			if (string.IsNullOrEmpty(ability) || !ModsHere())
			{
				return null;
			}
			if (modAbilities.TryGetValue(ability, out string named))
			{
				return named;
			}
			named = null;
			foreach ((string root, CharacterChain _) in mods)
			{
				if (AbilityFiles.List(root).Any(a => a.id == ability))
				{
					string text = AbilityFiles.NameOf(root, ability, StudioText.Current.Code);
					named = string.IsNullOrWhiteSpace(text) || text == ability ? null : text;
					break;
				}
			}
			modAbilities[ability] = named;
			return named;
		}

		/// <summary>No encounter names in the game's text: null (GameNames makes its id readable).</summary>
		public string Encounter(string encounter)
		{
			return null;
		}

		/// <summary>An adventure's name, its brief's title in the game's language (as the atlas shows it), or null.</summary>
		public string Adventure(string adventure)
		{
			return Look("adventure:" + adventure, () => Localized("ADVENTURE_BRIEF_" + adventure + "_TITLE"));
		}

		/// <summary>A status's name: the game's (its modifier's title, as the fight's tooltips name it), else a mod's of the program's mods folder (that title in the mod's text); or null for one with none.</summary>
		public string Status(string status)
		{
			string game = Look("status:" + status, () => AbilitiesDefinitions.instance.ability_modifiers.TryGetValue(status, out Modifier found) ? Localized(StatusKey(found.LocalizationId ?? found.modifierId)) : Localized(StatusKey(status)));
			if (game != null || string.IsNullOrEmpty(status) || !ModsHere())
			{
				return game;
			}
			if (modStatuses.TryGetValue(status, out string named))
			{
				return named;
			}
			named = null;
			foreach ((string root, CharacterChain _) in mods)
			{
				string text = AbilityFiles.Text(root, StatusKey(status), StudioText.Current.Code) ?? AbilityFiles.Text(root, StatusKey(status), StudioText.English);
				if (!string.IsNullOrWhiteSpace(text))
				{
					named = text;
					break;
				}
			}
			modStatuses[status] = named;
			return named;
		}

		/// <summary>The game's text key of a status's name (its modifier's text id's).</summary>
		public static string StatusKey(string localizationId)
		{
			return "COMBAT_MODIFIER_" + localizationId + "_TITLE";
		}

		/// <summary>A name looked up in the base game's content the first time (null while it hasn't been read, and not kept then).</summary>
		private string Look(string what, Func<string> lookup)
		{
			if (known.TryGetValue(what, out string name))
			{
				return name;
			}
			if (!Ready)
			{
				return null;
			}
			using (ContentSet.Use(StudioContent.Game))
			{
				name = lookup();
			}
			known[what] = name;
			return name;
		}

		/// <summary>A text key's text in the game's language (in the content in use), or null.</summary>
		internal static string Localized(string key)
		{
			if (string.IsNullOrEmpty(key))
			{
				return null;
			}
			string text = LocalizationManager.instance.LocalizeString(key);
			return string.IsNullOrEmpty(text) || text == key ? null : text;
		}
	}
}
