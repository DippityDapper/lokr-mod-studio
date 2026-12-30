using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Localization;
using UnityEngine;
using Path = System.IO.Path;

namespace Lokr.Studio
{
	/// <summary>Where a unit's body comes from, as codes.</summary>
	public static class UnitBodies
	{
		/// <summary>The game's own rig, in the units bundle, for its Model.</summary>
		public const string GameRig = "game_rig";

		/// <summary>A mod's rig (a folder with rig.json) swapped in for its rig name.</summary>
		public const string ModRig = "mod_rig";

		/// <summary>A mod's flipbook (a folder of numbered frames per animation) swapped in for its rig name.</summary>
		public const string ModFlipbook = "mod_flipbook";

		/// <summary>A mod's repaint of a game rig (a folder with repaint.json: the game rig's motion, some parts the mod's pictures) swapped in for its rig name.</summary>
		public const string ModRepaint = "mod_repaint";

		/// <summary>The body a mod's rig file stands for: a flipbook's folder (ending in /), a repaint's repaint.json, else a part rig.</summary>
		public static string OfModFile(string file)
		{
			if (file.EndsWith("/", StringComparison.Ordinal))
			{
				return ModFlipbook;
			}
			return file.EndsWith("/" + ModAssets.RepaintFile, StringComparison.OrdinalIgnoreCase) ? ModRepaint : ModRig;
		}

		/// <summary>No Model: nothing to show.</summary>
		public const string None = "none";
	}

	/// <summary>What an ability's settings say it is, as codes for the program's sentences and pickers (several at once).</summary>
	public static class AbilityHints
	{
		/// <summary>Strikes next to the caster (MELEE).</summary>
		public const string Melee = "melee";

		/// <summary>Reaches further than next to the caster: not melee, aimed at a unit or a hex.</summary>
		public const string Ranged = "ranged";

		/// <summary>Aimed at a unit.</summary>
		public const string UnitTarget = "unit_target";

		/// <summary>Aimed at a hex.</summary>
		public const string HexTarget = "hex_target";

		/// <summary>Aimed at the caster itself.</summary>
		public const string Self = "self";

		/// <summary>Has an area round what it is aimed at (AOE).</summary>
		public const string Area = "area";

		/// <summary>Helps (POSITIVE_EFFECT): heals, shields, strengthens.</summary>
		public const string Helps = "helps";

		/// <summary>Harms or hinders (NEGATIVE_EFFECT).</summary>
		public const string Harms = "harms";

		/// <summary>Never cast: a trait (PASSIVE).</summary>
		public const string Trait = "trait";

		/// <summary>May miss (HAS_CHANCE_TO_HIT).</summary>
		public const string MayMiss = "may_miss";
	}

	/// <summary>A unit as a picker lists it: its id, the game's text key of its name, whether it is a hero, its level and how many levels its line has, its Model (the view it is drawn with) and rig name, where its body comes from (UnitBodies), the mod it comes from (null: the game's), its default attack and abilities.</summary>
	[Serializable]
	public sealed class CatalogueUnit
	{
		public string id;

		/// <summary>The game's text key of its name (UNIT_name_NAME_).</summary>
		public string nameKey;

		public bool hero;

		/// <summary>Its level (its "level" stat; 0 when it has none).</summary>
		public int level;

		/// <summary>How many levels its line has, from its first (1 for a unit with no next level).</summary>
		public int levels;

		/// <summary>The first level of its line.</summary>
		public string firstLevel;

		/// <summary>Its next level, or null.</summary>
		public string nextLevel;

		/// <summary>Its Model: the view it is drawn with (the units bundle's prefab of that kind).</summary>
		public string model;

		/// <summary>Its rig's name (MetaExo).</summary>
		public string rig;

		/// <summary>Where its body comes from (UnitBodies).</summary>
		public string body;

		/// <summary>The mod it comes from, or null for the game's own.</summary>
		public string mod;

		public string defaultAbility;

		public List<string> abilities = new List<string>();
	}

	/// <summary>An ability as a picker lists it: its id, the game's text key of its name, its icon, the animation it plays, what its settings say it is (AbilityHints), and the mod it comes from (null: the game's).</summary>
	[Serializable]
	public sealed class CatalogueAbility
	{
		public string id;

		/// <summary>The game's text key of its name (SKILL_id_NAME).</summary>
		public string nameKey;

		public string icon;

		public string animation;

		public List<string> hints = new List<string>();

		public string mod;
	}

	/// <summary>An encounter as a picker lists it: its id (as its file or battlefield names it) and the mod it comes from (null: the game's).</summary>
	[Serializable]
	public sealed class CatalogueEncounter
	{
		public string id;

		public string mod;
	}

	/// <summary>The units, abilities and encounters of a content (the game's, with a mods folder's), for pickers: each unit's and ability's facts, which mod each comes from (a unit or ability the game hasn't, found in that mod's files; the last in load order wins), and the game's text for a name key.</summary>
	public sealed partial class ContentCatalogue
	{
		private static ContentSet gameEncountersOf;

		private static List<string> gameEncounters;

		private readonly StudioContent content;

		private List<CatalogueEncounter> encounters;

		private ContentCatalogue(StudioContent content)
		{
			this.content = content;
		}

		/// <summary>Every unit, by id order.</summary>
		public List<CatalogueUnit> Units { get; } = new List<CatalogueUnit>();

		/// <summary>Every ability, by id order.</summary>
		public List<CatalogueAbility> Abilities { get; } = new List<CatalogueAbility>();

		/// <summary>Every encounter a test fight can play, by id order (made when first asked for): the game's (its encounter files, the default script left out; its battlefields without a file aren't listed) and the loaded mods' (their encounter files and their battlefield folders, the last mod in load order winning).</summary>
		public List<CatalogueEncounter> Encounters => encounters ?? (encounters = EncountersOf(content));

		/// <summary>An encounter by id, or null.</summary>
		public CatalogueEncounter Encounter(string id)
		{
			return Encounters.FirstOrDefault(e => e.id == id);
		}

		/// <summary>The playable heroes at their first level.</summary>
		public IEnumerable<CatalogueUnit> Heroes => Units.Where(u => u.hero && u.firstLevel == u.id);

		/// <summary>The units that aren't heroes.</summary>
		public IEnumerable<CatalogueUnit> Enemies => Units.Where(u => !u.hero);

		/// <summary>The units a mod brings.</summary>
		public IEnumerable<CatalogueUnit> ModUnits => Units.Where(u => u.mod != null);

		/// <summary>A unit by id, or null.</summary>
		public CatalogueUnit Unit(string id)
		{
			return Units.FirstOrDefault(u => u.id == id);
		}

		/// <summary>An ability by id, or null.</summary>
		public CatalogueAbility Ability(string id)
		{
			return Abilities.FirstOrDefault(a => a.id == id);
		}

		private readonly Dictionary<string, string> modNames = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>A loaded mod's name (its mod.json "name"; its id when it names none, or when the mod isn't loaded), by its id: how every picker says where something comes from.</summary>
		public string ModName(string id)
		{
			return id != null && modNames.TryGetValue(id, out string name) && !string.IsNullOrEmpty(name) ? name : id;
		}

		private readonly Dictionary<string, string> modRoots = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>A loaded mod's folder by its id, or null (none given, or the mod isn't loaded): where its own pictures are (an ability's icon in its art/).</summary>
		public string ModRoot(string id)
		{
			return id != null && modRoots.TryGetValue(id, out string root) && !string.IsNullOrEmpty(root) ? root : null;
		}

		/// <summary>The game's text for a key in the game's language (a mod's text for its own keys), or null when it has none: the game's own words, shown as the game has them.</summary>
		public string Text(string key)
		{
			if (string.IsNullOrEmpty(key))
			{
				return null;
			}
			using (content.Use())
			{
				try
				{
					string text = LocalizationManager.instance.LocalizeString(key);
					return string.IsNullOrEmpty(text) || text == key ? null : text;
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_CONTENT no text for " + key + ": " + exception.Message);
					return null;
				}
			}
		}

		/// <summary>A unit's name as its text writes it (Text of its name key), else as the game's own text spells it for three of its summoned units (UNIT_..._ _NAME_0001 with two underscores: the Bombardier's Badaboom Decoy, the mine, the summoned skeleton); null when it has none.</summary>
		public string UnitName(CatalogueUnit unit)
		{
			if (unit == null || string.IsNullOrEmpty(unit.nameKey))
			{
				return null;
			}
			string text = Text(unit.nameKey);
			const string Ending = "_NAME_";
			if (string.IsNullOrEmpty(text) && unit.nameKey.EndsWith(Ending, StringComparison.Ordinal))
			{
				text = Text(unit.nameKey.Substring(0, unit.nameKey.Length - Ending.Length) + "_" + Ending);
			}
			return string.IsNullOrEmpty(text) ? null : text;
		}

		/// <summary>The catalogue of a content as it is read now.</summary>
		public static ContentCatalogue Of(StudioContent content)
		{
			ContentCatalogue catalogue = new ContentCatalogue(content);
			HashSet<string> gameUnits;
			HashSet<string> gameAbilities;
			using (ContentSet.Use(StudioContent.Game))
			{
				gameUnits = new HashSet<string>(UnityDefinitionsParser.instance.Definitions.Keys);
				gameAbilities = new HashSet<string>(AbilitiesDefinitions.instance.abilities.Keys);
			}
			using (content.Use())
			{
				IDictionary<string, UnitDefinition> definitions = UnityDefinitionsParser.instance.Definitions;
				Dictionary<string, string> rigs = ModRigFiles();
				List<ModPack> mods = content.ModsRoot == null ? new List<ModPack>() : ContentFileSystem.Mods.Where(m => m.Loaded).ToList();
				foreach (ModPack mod in mods.Where(m => m.manifest != null && !string.IsNullOrEmpty(m.Id)))
				{
					catalogue.modNames[mod.Id] = mod.manifest.name;
					catalogue.modRoots[mod.Id] = mod.root;
				}
				Dictionary<string, string> unitMods = Owners(definitions.Keys.Where(id => !gameUnits.Contains(id)), mods, "balance/unitdefinitions", content.Edits);
				Dictionary<string, string> earlier = new Dictionary<string, string>();
				foreach (UnitDefinition definition in definitions.Values.OrderBy(d => d.id, StringComparer.Ordinal))
				{
					if (!string.IsNullOrEmpty(definition.nextLevelArchetype) && !earlier.ContainsKey(definition.nextLevelArchetype))
					{
						earlier[definition.nextLevelArchetype] = definition.id;
					}
				}
				foreach (UnitDefinition definition in definitions.Values.OrderBy(d => d.id, StringComparer.Ordinal))
				{
					catalogue.Units.Add(Describe(definition, definitions, earlier, rigs, unitMods));
				}
				Dictionary<string, Ability> abilities = AbilitiesDefinitions.instance.abilities;
				Dictionary<string, string> abilityMods = Owners(abilities.Keys.Where(id => !gameAbilities.Contains(id)), mods, "balance/abilitiesscript", content.Edits);
				foreach (Ability ability in abilities.Values.OrderBy(a => a.abilityId, StringComparer.Ordinal))
				{
					catalogue.Abilities.Add(new CatalogueAbility
					{
						id = ability.abilityId,
						nameKey = "SKILL_" + (ability.LocalizationId ?? ability.abilityId) + "_NAME",
						icon = ability.Icon,
						animation = ability.animationId,
						hints = Hints(ability.AbilityBehavior),
						mod = abilityMods.TryGetValue(ability.abilityId, out string mod) ? mod : null
					});
				}
			}
			return catalogue;
		}

		/// <summary>What an ability's behaviour flags say it is (AbilityHints).</summary>
		public static List<string> Hints(AbilityBehavior behavior)
		{
			List<string> hints = new List<string>();
			bool melee = behavior.HasFlag(AbilityBehavior.MELEE);
			bool self = behavior.HasFlag(AbilityBehavior.SELF_TARGET);
			bool unit = behavior.HasFlag(AbilityBehavior.UNIT_TARGET);
			bool hex = behavior.HasFlag(AbilityBehavior.POINT_TARGET);
			bool trait = behavior.HasFlag(AbilityBehavior.PASSIVE);
			if (melee)
			{
				hints.Add(AbilityHints.Melee);
			}
			else if ((unit || hex) && !self && !trait)
			{
				hints.Add(AbilityHints.Ranged);
			}
			if (unit)
			{
				hints.Add(AbilityHints.UnitTarget);
			}
			if (hex)
			{
				hints.Add(AbilityHints.HexTarget);
			}
			if (self)
			{
				hints.Add(AbilityHints.Self);
			}
			if (behavior.HasFlag(AbilityBehavior.AOE))
			{
				hints.Add(AbilityHints.Area);
			}
			if (behavior.HasFlag(AbilityBehavior.POSITIVE_EFFECT))
			{
				hints.Add(AbilityHints.Helps);
			}
			if (behavior.HasFlag(AbilityBehavior.NEGATIVE_EFFECT))
			{
				hints.Add(AbilityHints.Harms);
			}
			if (trait)
			{
				hints.Add(AbilityHints.Trait);
			}
			if (behavior.HasFlag(AbilityBehavior.HAS_CHANCE_TO_HIT))
			{
				hints.Add(AbilityHints.MayMiss);
			}
			return hints;
		}

		private static CatalogueUnit Describe(UnitDefinition definition, IDictionary<string, UnitDefinition> definitions, Dictionary<string, string> earlier, Dictionary<string, string> rigs, Dictionary<string, string> mods)
		{
			string first = definition.id;
			HashSet<string> seen = new HashSet<string> { first };
			while (earlier.TryGetValue(first, out string before) && seen.Add(before))
			{
				first = before;
			}
			int levels = 1;
			HashSet<string> chain = new HashSet<string> { first };
			for (string next = Next(first, definitions); next != null && chain.Add(next); next = Next(next, definitions))
			{
				levels++;
			}
			string body = string.IsNullOrEmpty(definition.kind) ? UnitBodies.None : UnitBodies.GameRig;
			if (definition.metaExo != null && rigs.TryGetValue(definition.metaExo, out string file))
			{
				body = UnitBodies.OfModFile(file);
			}
			return new CatalogueUnit
			{
				id = definition.id,
				nameKey = string.IsNullOrEmpty(definition.name) ? null : TextKeys.UnitName(definition.name),
				hero = definition.IsPlayableHero,
				level = definition.stats != null && definition.stats.TryGetValue("level", out float level) ? Mathf.RoundToInt(level) : 0,
				levels = levels,
				firstLevel = first,
				nextLevel = Next(definition.id, definitions),
				model = definition.kind,
				rig = definition.metaExo,
				body = body,
				mod = mods.TryGetValue(definition.id, out string mod) ? mod : null,
				defaultAbility = definition.defaultSkill,
				abilities = definition.skills != null ? new List<string>(definition.skills) : new List<string>()
			};
		}

		/// <summary>A content's encounters: the game's encounter files (read once a session), then each loaded mod's encounter files and battlefield folders, by id.</summary>
		private static List<CatalogueEncounter> EncountersOf(StudioContent content)
		{
			if (gameEncounters == null || gameEncountersOf != StudioContent.Game)
			{
				using (ContentSet.Use(StudioContent.Game))
				{
					gameEncounters = EncounterJsonLoader.Files().Keys.Where(id => id != EncounterJsonLoader.DefaultScript).ToList();
				}
				gameEncountersOf = StudioContent.Game;
			}
			Dictionary<string, string> owners = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (string id in gameEncounters)
			{
				owners[id] = null;
			}
			if (content.ModsRoot != null)
			{
				using (content.Use())
				{
					foreach (ModPack mod in ContentFileSystem.Mods.Where(m => m.Loaded))
					{
						foreach (string folder in ContentPackages.ModFoldersOnDisk(EncounterJsonLoader.Folder, mod.root).Where(Directory.Exists))
						{
							foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories))
							{
								owners[Path.GetFileNameWithoutExtension(file)] = mod.Id;
							}
						}
					}
					foreach ((string asset, string modId, string file) in ModAssets.All())
					{
						if (asset.StartsWith("templates/", StringComparison.Ordinal) && file.EndsWith(ModAssets.BoardFile, StringComparison.OrdinalIgnoreCase))
						{
							owners[asset.Substring("templates/".Length)] = modId;
						}
					}
				}
			}
			return owners.OrderBy(o => o.Key, StringComparer.Ordinal).Select(o => new CatalogueEncounter { id = o.Key, mod = o.Value }).ToList();
		}

		private static string Next(string id, IDictionary<string, UnitDefinition> definitions)
		{
			return definitions.TryGetValue(id, out UnitDefinition definition) && !string.IsNullOrEmpty(definition.nextLevelArchetype) && definitions.ContainsKey(definition.nextLevelArchetype) ? definition.nextLevelArchetype : null;
		}

		/// <summary>The mods' rigs and flipbooks for units, by rig name, with what makes each (its rig.json, or a flipbook's folder, ending in /), from the mod's root.</summary>
		private static Dictionary<string, string> ModRigFiles()
		{
			Dictionary<string, string> rigs = new Dictionary<string, string>();
			foreach ((string asset, string modId, string file) in ModAssets.All())
			{
				if (asset.StartsWith("units/", StringComparison.Ordinal) && (file.EndsWith(ModAssets.RigFile, StringComparison.OrdinalIgnoreCase) || file.EndsWith("/", StringComparison.Ordinal)))
				{
					rigs[asset.Substring("units/".Length)] = file;
				}
			}
			return rigs;
		}

		/// <summary>For ids the game hasn't, the mod whose files of a content kind (on disk, or unsaved) name them, the last mod in load order winning.</summary>
		private static Dictionary<string, string> Owners(IEnumerable<string> ids, List<ModPack> mods, string systemFolder, IReadOnlyDictionary<string, string> edits)
		{
			List<string> wanted = ids.ToList();
			Dictionary<string, string> owners = new Dictionary<string, string>();
			if (wanted.Count == 0)
			{
				return owners;
			}
			foreach (ModPack mod in mods)
			{
				string root = Path.GetFullPath(mod.root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
				List<string> folders = ContentPackages.ModFoldersOnDisk(systemFolder, mod.root).Select(f => Path.GetFullPath(f).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).ToList();
				Dictionary<string, string> texts = new Dictionary<string, string>();
				foreach (string folder in folders.Where(Directory.Exists))
				{
					foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories))
					{
						texts[Path.GetFullPath(file)] = null;
					}
				}
				foreach (KeyValuePair<string, string> edit in edits.Where(e => e.Key.StartsWith(root, StringComparison.Ordinal) && folders.Any(f => e.Key.StartsWith(f, StringComparison.Ordinal))))
				{
					texts[edit.Key] = edit.Value;
				}
				foreach (KeyValuePair<string, string> file in texts)
				{
					string text = file.Value ?? File.ReadAllText(file.Key);
					foreach (string id in wanted.Where(id => text.Contains("\"" + id + "\"")))
					{
						owners[id] = mod.Id;
					}
				}
			}
			return owners;
		}
	}
}
